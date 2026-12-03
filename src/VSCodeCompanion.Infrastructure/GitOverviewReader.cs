using System.Globalization;
using VSCodeCompanion.Core;

namespace VSCodeCompanion.Infrastructure;

public sealed class GitOverviewReader : IGitOverviewReader
{
    private readonly SemaphoreSlim gate = new(1, 1);
    public async Task<GitOverview> ReadAsync(string path, CancellationToken token)
    {
        await gate.WaitAsync(token);
        try
        {
            var git = GitStatusReader.FindGit() ?? throw new IOException("Git was not found on PATH.");
            var request = GitStatusReader.BuildRequest(git, ProjectPaths.Normalize(path));
            request.ArgumentList.Remove("--no-ahead-behind");
            request.ArgumentList.Add("--ahead-behind");
            request.ArgumentList.Remove("--untracked-files=normal");
            request.ArgumentList.Add("--untracked-files=all");
            var result = await BoundedProcessRunner.RunAsync(request, TimeSpan.FromSeconds(30), token);
            if (result.ExitCode != 0) throw new IOException($"Git overview unavailable: {result.Error.Trim()[..Math.Min(800, result.Error.Trim().Length)]}");
            var parsed = GitPorcelainParser.ParseDetails(result.Output);
            var status = parsed.Status with { CheckedUtc = DateTimeOffset.UtcNow };
            var warnings = new List<string>();
            if (parsed.Changes.Length > 5000) warnings.Add("Only the first 5,000 changed paths are displayed; counts include all returned paths.");
            GitCommit[] commits = [];
            if (status.HasCommits)
            {
                // Reuse the same environment protections, but replace status arguments.
                request.ArgumentList.Clear();
                foreach (var arg in new[] { "--no-optional-locks", "--no-pager", "log", "-30", "-z", "--no-show-signature", "--no-decorate", "--no-color", "--no-notes", "--format=%H%x00%h%x00%an%x00%aI%x00%s", "HEAD", "--" }) request.ArgumentList.Add(arg);
                try
                {
                    var history = await BoundedProcessRunner.RunAsync(request, TimeSpan.FromSeconds(30), token);
                    if (history.ExitCode != 0) throw new IOException($"Git history exited with code {history.ExitCode}.");
                    commits = ParseHistory(history.Output);
                }
                catch (Exception ex) when (ex is IOException or TimeoutException or FormatException)
                { warnings.Add($"History unavailable: {ex.Message}"); }
            }
            return new(status, parsed.Changes.Take(5000).ToArray(), commits, warnings.ToArray());
        }
        finally { gate.Release(); }
    }

    public static GitCommit[] ParseHistory(string output)
    {
        if (output.Length == 0) return [];
        if (!output.EndsWith('\0')) throw new FormatException("Truncated Git history.");
        var fields = output[..^1].Split('\0');
        if (fields.Length % 5 != 0) throw new FormatException("Malformed Git history.");
        var commits = new List<GitCommit>();
        for (var i = 0; i < fields.Length; i += 5)
        {
            if (!DateTimeOffset.TryParse(fields[i + 3], CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)) throw new FormatException("Invalid commit timestamp.");
            commits.Add(new(fields[i], fields[i + 1], fields[i + 2], date, fields[i + 4]));
        }
        return commits.ToArray();
    }
}
