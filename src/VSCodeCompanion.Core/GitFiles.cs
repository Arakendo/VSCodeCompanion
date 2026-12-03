namespace VSCodeCompanion.Core;
public sealed record GitTreeEntry(string Name, string ObjectId, string Type, string Mode)
{
    public bool IsDirectory => Type == "tree";
    public string Label => IsDirectory ? Name + "/" : Type == "commit" ? Name + " (submodule)" : Mode == "120000" ? Name + " (symlink)" : Name;
}
public interface IGitFilesReader
{
    Task<GitTreeEntry[]> TreeAsync(string repository, string objectId, CancellationToken token);
    Task<string> PreviewAsync(string repository, GitTreeEntry entry, CancellationToken token);
    Task<string> PatchAsync(string repository, HistoryCommit commit, CancellationToken token);
}

public enum GitDiffKind { Commits, Staged, Unstaged }
public sealed record GitDiffReport(string Context, string Patch)
{
    public string Root { get; init; } = "";
    public GitChangedFile[] Files { get; init; } = [];
}
public sealed record GitChangedFile(string Path, string Status, string BeforeId, string AfterId, string BeforeMode, string AfterMode, bool WorkingTree)
{
    public string Label => $"{Status} · {Path}";
}
public sealed record GitFileDiff(string Name, string? Before, string? After, string Description)
{
    public bool Available => Before is not null && After is not null;
}
public interface IGitDiffContentReader
{
    Task<GitFileDiff> ReadDiffAsync(string root, GitChangedFile file, CancellationToken token);
}
public interface IGitComparisonReader
{
    Task<GitDiffReport> CompareAsync(string repository, GitDiffKind kind, string from, string to, CancellationToken token);
}
