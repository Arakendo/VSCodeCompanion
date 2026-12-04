using VSCodeCompanion.Core;
namespace VSCodeCompanion.Infrastructure;

public sealed class GitRepositoryReader : IGitRepositoryReader
{
    private static async Task<string> Run(string path, CancellationToken token, params string[] args)
    {
        var request = GitStatusReader.BuildRequest(GitStatusReader.FindGit() ?? throw new IOException("Git not found."), path);
        request.ArgumentList.Clear();
        foreach (var arg in new[] { "--no-optional-locks", "--no-pager" }.Concat(args)) request.ArgumentList.Add(arg);
        var result = await BoundedProcessRunner.RunAsync(request, TimeSpan.FromSeconds(30), token);
        if (result.ExitCode != 0) throw new IOException(result.Error.Trim()[..Math.Min(800, result.Error.Trim().Length)]);
        return result.Output;
    }
    public async Task<RepositorySnapshot> ReadAsync(string path, CancellationToken token)
    {
        var status = await new GitStatusReader().ReadAsync(path, token);
        if (status.Availability != GitAvailability.Available) throw new IOException(status.Error ?? "Not a Git repository.");
        var output = await Run(path, token, "for-each-ref", "--format=%(refname)%00%(objectname)%00%(HEAD)%00%(symref)", "refs/heads", "refs/remotes");
        var branches = output.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(line =>
        {
            var f = line.TrimEnd('\r').Split('\0');
            if (f.Length != 4 || !IsObjectId(f[1])) throw new FormatException("Malformed branch data.");
            return new RepositoryBranch(f[0], f[1], f[2] == "*", string.IsNullOrEmpty(f[3]) ? null : f[3]);
        }).ToList();
        if (!status.HasCommits && status.Branch is { } unborn) branches.Add(new("refs/heads/" + unborn, "", true));
        var head = status.HasCommits ? (await Run(path, token, "rev-parse", "--verify", "HEAD")).Trim() : null;
        var targets = branches.Where(b => b.SymbolicTarget is not null).Select(b => b.SymbolicTarget).ToHashSet();
        branches = branches.Select(b => b with { IsRemoteDefault = targets.Contains(b.Ref) }).ToList();
        var tags = await Run(path, token, "for-each-ref", "--format=%(refname)%00%(objecttype)%00%(objectname)%00%(*objecttype)%00%(*objectname)", "refs/tags");
        var tagRefs = new List<RepositoryTag>();
        foreach (var line in tags.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            var f = line.TrimEnd('\r').Split('\0');
            if (f.Length != 5) throw new FormatException("Malformed tag data.");
            // Only commit tags belong in commit history; annotated tags are peeled.
            var target = f[1] == "commit" ? f[2] : f[3] == "commit" ? f[4] : null;
            if (target is not null && IsObjectId(target)) tagRefs.Add(new(f[0], target));
        }
        return new(branches.ToArray(), status.IsDetached ? "Detached HEAD" : status.Branch ?? "Unknown", head) { Tags = tagRefs.ToArray() };
    }
    public async Task<HistoryCommit[]> HistoryAsync(string path, string tip, int count, CancellationToken token)
    {
        if (!IsObjectId(tip) || count is < 1 or > 2000) throw new ArgumentException("Invalid history request.");
        var output = await Run(path, token, "log", "--topo-order", "-" + count, "-z", "--no-show-signature", "--no-color", "--no-decorate", "--no-notes", "--format=%H%x00%P%x00%s%x00%an%x00%aI", tip, "--");
        if (output.Length == 0) return [];
        if (!output.EndsWith('\0')) throw new FormatException("Truncated history.");
        var fields = output[..^1].Split('\0');
        if (fields.Length % 5 != 0) throw new FormatException("Malformed history.");
        var result = new List<HistoryCommit>();
        for (var i = 0; i < fields.Length; i += 5)
        {
            var parents = fields[i + 1].Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (!IsObjectId(fields[i]) || parents.Any(p => !IsObjectId(p))) throw new FormatException("Invalid commit ID.");
            result.Add(new(fields[i], parents, fields[i + 2], fields[i + 3], fields[i + 4]));
        }
        return result.ToArray();
    }
    private static bool IsObjectId(string value) => value.Length is 40 or 64 && value.All(Uri.IsHexDigit);
}
