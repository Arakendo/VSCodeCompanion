using System.Globalization;
using VSCodeCompanion.Core;
namespace VSCodeCompanion.Infrastructure;
public sealed class GitFilesReader : IGitFilesReader, IGitComparisonReader, IGitDiffContentReader
{
    private static void Validate(string id)
    {
        if (id.Length is not (40 or 64) || !id.All(Uri.IsHexDigit)) throw new ArgumentException("Invalid Git object ID.");
    }
    private static async Task<string> Run(string path, CancellationToken token, params string[] args)
    {
        var request = GitStatusReader.BuildRequest(GitStatusReader.FindGit() ?? throw new IOException("Git not found."), path);
        request.ArgumentList.Clear();
        foreach (var arg in new[] { "--no-optional-locks", "--no-pager", "-c", "core.fsmonitor=false", "-c", "core.untrackedCache=false" }.Concat(args)) request.ArgumentList.Add(arg);
        var result = await BoundedProcessRunner.RunAsync(request, TimeSpan.FromSeconds(30), token);
        if (result.ExitCode != 0) throw new IOException(result.Error.Trim()[..Math.Min(800, result.Error.Trim().Length)]);
        return result.Output;
    }
    public async Task<GitDiffReport> CompareAsync(string repository, GitDiffKind kind, string from, string to, CancellationToken token)
    {
        string[] options = ["--no-ext-diff", "--no-textconv", "--no-color", "--no-renames", "--no-relative", "--ignore-submodules=all"];
        string patch;
        string context;
        string raw;
        var root = (await Run(repository, token, "rev-parse", "--show-toplevel")).TrimEnd('\r', '\n');
        if (kind == GitDiffKind.Commits)
        {
            async Task<string> Resolve(string revision)
            {
                if (string.IsNullOrWhiteSpace(revision) || revision.Contains('\0') || revision.Length > 1024) throw new ArgumentException("Enter a branch name or commit ID.");
                var id = (await Run(repository, token, "rev-parse", "--verify", "--end-of-options", revision.Trim() + "^{commit}")).Trim();
                Validate(id); return id;
            }
            var before = from == "(empty tree)" ? (await Run(root, token, "hash-object", "-t", "tree", "--stdin")).Trim() : await Resolve(from);
            var after = await Resolve(to);
            patch = await Run(repository, token, ["diff", ..options, before, after, "--"]);
            raw = await Run(root, token, ["diff", ..options, "--raw", "-z", "--no-abbrev", before, after, "--"]);
            context = $"From {before} → To {after} · direct snapshot comparison (not merge-base)";
        }
        else
        {
            if (kind is not (GitDiffKind.Staged or GitDiffKind.Unstaged)) throw new ArgumentException("Unknown comparison mode.");
            var status = await new GitStatusReader().ReadAsync(repository, token);
            if (status.Availability != GitAvailability.Available) throw new IOException(status.Error ?? "Repository unavailable.");
            patch = await Run(repository, token, kind == GitDiffKind.Staged ? ["diff", ..options, "--cached", "--"] : ["diff", ..options, "--"]);
            raw = await Run(root, token, kind == GitDiffKind.Staged ? ["diff", ..options, "--raw", "-z", "--no-abbrev", "--cached", "--"] : ["diff", ..options, "--raw", "-z", "--no-abbrev", "--"]);
            var after = await new GitStatusReader().ReadAsync(repository, token);
            if (after.Availability != GitAvailability.Available || after.Branch != status.Branch || after.IsDetached != status.IsDetached)
                throw new IOException("Checkout changed during inspection. Refresh to try again.");
            context = $"Current checkout: {(status.IsDetached ? "Detached HEAD" : status.Branch)} · " +
                (kind == GitDiffKind.Staged ? "HEAD → index" : "Index → working tree") + " · may change externally";
        }
        return new(context + " · untracked files and submodule changes excluded", patch.Length == 0 ? "No differences in this comparison." : patch)
        { Root = root, Files = ParseChangedFiles(raw, kind == GitDiffKind.Unstaged) };
    }

    public static GitChangedFile[] ParseChangedFiles(string raw, bool workingTree)
    {
        var records = raw.Split('\0'); var files = new List<GitChangedFile>();
        for (var i = 0; i < records.Length - 1; i += 2)
        {
            var header = records[i].Split(' ');
            if (header.Length != 5 || !header[0].StartsWith(':') || records[i + 1].Length == 0)
                throw new FormatException("Invalid changed-file record.");
            Validate(header[2]); Validate(header[3]);
            files.Add(new(records[i + 1], header[4], header[2], header[3], header[0][1..], header[1], workingTree));
            if (files.Count > 10000) throw new IOException("Comparison exceeds the 10,000-file display limit.");
        }
        return files.ToArray();
    }

    public async Task<GitFileDiff> ReadDiffAsync(string root, GitChangedFile file, CancellationToken token)
    {
        try
        {
            if (file.Status == "U") throw new IOException("Unmerged file: use the patch view to inspect conflict state.");
            if (new[] { file.BeforeMode, file.AfterMode }.Any(m => m is not ("000000" or "100644" or "100755")))
                throw new IOException("Symlink and submodule content is not opened in the file diff.");
            var before = await BlobTextAsync(root, file.BeforeId, token);
            var after = file.WorkingTree && file.AfterMode != "000000"
                ? await WorkingTextAsync(root, file.Path, token) : await BlobTextAsync(root, file.AfterId, token);
            return new(file.Path, before, after, file.WorkingTree ? "Before: index snapshot · After: working file read on selection; refresh after external edits" : "Before → After · pinned Git blobs");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Text.DecoderFallbackException)
        { return new(file.Path, null, null, ex.Message); }
    }

    private static async Task<string> BlobTextAsync(string root, string id, CancellationToken token)
    {
        Validate(id);
        if (id.All(c => c == '0')) return "";
        var size = await Run(root, token, "cat-file", "-s", id);
        if (!long.TryParse(size.Trim(), out var length) || length > 128 * 1024) throw new IOException("File exceeds the 128 KiB per-side preview limit.");
        var text = await Run(root, token, "cat-file", "blob", id);
        ValidateText(text); return text;
    }

    private static void ValidateText(string text)
    {
        if (text.Contains('\0') || text.Contains('\uFFFD')) throw new IOException("Binary or non-UTF-8 content is not shown as a text diff.");
    }

    private static async Task<string> WorkingTextAsync(string root, string relative, CancellationToken token)
    {
        if (System.IO.Path.IsPathRooted(relative) || relative.Contains(':') || relative.Split('/', '\\').Any(p => p is ".." or "." or ""))
            throw new IOException("Invalid repository-relative file path.");
        var fullRoot = System.IO.Path.GetFullPath(root);
        var path = System.IO.Path.GetFullPath(System.IO.Path.Combine(fullRoot, relative));
        if (!path.StartsWith(fullRoot.TrimEnd(System.IO.Path.DirectorySeparatorChar) + System.IO.Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new IOException("File path is outside the repository.");
        for (var current = path; current is not null; current = System.IO.Path.GetDirectoryName(current))
            if ((File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0) throw new IOException("Reparse-point paths are not previewed.");
        var stamp = File.GetLastWriteTimeUtc(path);
        await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, FileOptions.Asynchronous);
        if (stream.Length > 128 * 1024) throw new IOException("File exceeds the 128 KiB per-side preview limit.");
        using var reader = new StreamReader(stream, new System.Text.UTF8Encoding(false, true), detectEncodingFromByteOrderMarks: false);
        var text = await reader.ReadToEndAsync(token);
        if (File.GetLastWriteTimeUtc(path) != stamp) throw new IOException("Working file changed while reading. Refresh and retry.");
        ValidateText(text); return text;
    }

    public async Task<GitTreeEntry[]> TreeAsync(string repository, string objectId, CancellationToken token)
    {
        Validate(objectId);
        var output = await Run(repository, token, "ls-tree", "-z", objectId);
        var entries = new List<GitTreeEntry>();
        foreach (var record in output.Split('\0', StringSplitOptions.RemoveEmptyEntries))
        {
            var tab = record.IndexOf('\t');
            if (tab < 0) throw new FormatException("Invalid tree entry.");
            var header = record[..tab].Split(' ');
            if (header.Length != 3) throw new FormatException("Invalid tree entry.");
            Validate(header[2]);
            entries.Add(new(record[(tab + 1)..], header[2], header[1], header[0]));
        }
        if (entries.Count > 10000) throw new IOException("This folder exceeds the 10,000-entry display limit.");
        return entries.OrderByDescending(e => e.IsDirectory).ThenBy(e => e.Name, StringComparer.Ordinal).ToArray();
    }
    public async Task<string> PreviewAsync(string repository, GitTreeEntry entry, CancellationToken token)
    {
        Validate(entry.ObjectId);
        if (entry.Type != "blob") return "Submodule contents are not loaded. No fetch or checkout is performed.";
        var size = await Run(repository, token, "cat-file", "-s", entry.ObjectId);
        if (!long.TryParse(size.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var length)) throw new FormatException("Invalid blob size.");
        if (length > 128 * 1024) return $"Preview unavailable: {length:N0} bytes exceeds the 128 KiB limit.";
        var text = await Run(repository, token, "cat-file", "blob", entry.ObjectId);
        if (text.Contains('\0')) return "Binary content is not previewed.";
        return text.Length == 0 ? "(Empty file)" : text;
    }
    public async Task<string> PatchAsync(string repository, HistoryCommit commit, CancellationToken token)
    {
        Validate(commit.Id);
        string patch;
        string[] options = ["--no-ext-diff", "--no-textconv", "--no-color", "--no-renames"];
        if (commit.Parents.Length > 0)
        {
            Validate(commit.Parents[0]);
            patch = await Run(repository, token, ["diff", ..options, commit.Parents[0], commit.Id, "--"]);
        }
        else patch = await Run(repository, token, ["show", "--format=", "--root", ..options, commit.Id, "--"]);
        return patch.Length == 0 ? "No changes against the first parent (or empty root commit)." : patch;
    }
}
