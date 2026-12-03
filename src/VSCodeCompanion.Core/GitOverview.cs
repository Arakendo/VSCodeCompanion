namespace VSCodeCompanion.Core;

public sealed record GitChange(string Path, string? OriginalPath, string IndexStatus, string WorktreeStatus, bool IsConflict, bool IsUntracked)
{
    public string DisplayPath => OriginalPath is null ? Path : $"{OriginalPath} → {Path}";
    public string Label => IsConflict ? "Conflict" : IsUntracked ? "Untracked" : $"Index: {Describe(IndexStatus)} · Working tree: {Describe(WorktreeStatus)}";
    private static string Describe(string code) => code switch
    { "." => "unchanged", "M" => "modified", "A" => "added", "D" => "deleted", "R" => "renamed", "C" => "copied", "T" => "type changed", _ => code };
}
public sealed record GitCommit(string Id, string ShortId, string Author, DateTimeOffset AuthoredUtc, string Subject)
{
    public string Byline => $"{ShortId} · {Author} · {AuthoredUtc.LocalDateTime:g}";
}
public sealed record GitOverview(GitStatus Status, GitChange[] Changes, GitCommit[] Commits, string[] Warnings)
{
    public string BranchLabel => Status.IsDetached ? "Detached HEAD" : Status.Branch ?? "Unknown branch";
    public string SyncLabel => Status.IsDetached ? "Detached HEAD · no branch upstream" : Status.Upstream is null ? "No upstream configured" :
        Status.Ahead is { } ahead && Status.Behind is { } behind ? $"{Status.Upstream} · {ahead} ahead · {behind} behind" : $"{Status.Upstream} · comparison unavailable";
    public string Counts => $"{Status.StagedCount} staged · {Status.ModifiedCount} modified · {Status.UntrackedCount} untracked · {Status.ConflictCount} conflicts";
    public string LatestCommit => Commits.FirstOrDefault() is { } commit ? $"{commit.Subject} — {commit.Byline}" : Status.HasCommits ? "Latest commit unavailable" : "No commits yet";
}
public interface IGitOverviewReader
{
    Task<GitOverview> ReadAsync(string path, CancellationToken token);
}
