namespace VSCodeCompanion.Core;

public sealed record RepositoryBranch(string Ref, string Tip, bool IsCurrent, string? SymbolicTarget = null)
{
    public bool IsRemoteDefault { get; init; }
    public string Remote => IsLocal ? "" : Name.Split('/')[0];
    public string RemoteName => IsLocal ? Name : Name[(Remote.Length + 1)..];
    public bool IsLocal => Ref.StartsWith("refs/heads/", StringComparison.Ordinal);
    public string Name => Ref.Replace("refs/heads/", "").Replace("refs/remotes/", "");
    public string Label => (IsCurrent ? "Current · " : IsLocal ? "Local · " : "Remote · ") + Name;
}
public sealed record HistoryCommit(string Id, string[] Parents, string Subject, string Author, string Date)
{
    public string ShortId => Id[..Math.Min(10, Id.Length)];
    public string DisplayDate => DateTimeOffset.TryParse(Date, out var date) ? date.LocalDateTime.ToString("MMM d, yyyy · h:mm tt", System.Globalization.CultureInfo.CurrentCulture) : Date;
    public string Byline => $"{ShortId} · {DisplayDate}";
    public string AuthorDate => $"{Author} · {DisplayDate}";
}
public sealed record RepositoryTag(string Ref, string Tip);
public sealed record RepositorySnapshot(RepositoryBranch[] Branches, string Current, string? Head)
{
    public RepositoryTag[] Tags { get; init; } = [];
}
public sealed record CommitReference(string Name, string Ref, bool IsTag, bool IsRemote, bool IsHead)
{
    public bool IsLocal => !IsTag && !IsRemote && !IsHead;
}

public interface IGitRepositoryReader
{
    Task<RepositorySnapshot> ReadAsync(string path, CancellationToken token);
    Task<HistoryCommit[]> HistoryAsync(string path, string tip, int count, CancellationToken token);
}
public sealed record GraphSegment(int FromLane, int ToLane, bool Upper, int ColorLane);
public sealed record GraphRow(HistoryCommit Commit, int Lane, GraphSegment[] Segments, int Width)
{
    public CommitReference[] References { get; init; } = [];
}
public static class GitGraphLayout
{
    public static GraphRow[] Build(IReadOnlyList<HistoryCommit> commits)
    {
        var lanes = new List<string>();
        var rows = new List<GraphRow>();
        foreach (var commit in commits)
        {
            var lane = lanes.IndexOf(commit.Id);
            if (lane < 0) { lane = lanes.Count; lanes.Add(commit.Id); }
            var before = lanes.ToArray();
            lanes.RemoveAt(lane);
            var insert = lane;
            foreach (var parent in commit.Parents)
                if (!lanes.Contains(parent)) lanes.Insert(Math.Min(insert++, lanes.Count), parent);
            var segments = new List<GraphSegment>();
            for (var i = 0; i < before.Length; i++)
            {
                if (before[i] == commit.Id) { if (rows.Count > 0) segments.Add(new(i, lane, true, lane)); continue; }
                var next = lanes.IndexOf(before[i]);
                segments.Add(new(i, i, true, i));
                segments.Add(new(i, next, false, i));
            }
            foreach (var parent in commit.Parents) segments.Add(new(lane, lanes.IndexOf(parent), false, lane));
            rows.Add(new(commit, lane, segments.ToArray(), Math.Max(before.Length, lanes.Count)));
        }
        var width = rows.Count == 0 ? 1 : rows.Max(r => r.Width);
        return rows.Select(r => r with { Width = width }).ToArray();
    }
}
public sealed record BranchTask(Guid Id, string Text, bool Done);
public sealed record BranchNotes(string Scratchpad, BranchTask[] Tasks);
public interface IBranchNotesStore
{
    Task<BranchNotes> LoadAsync(Guid project, string branch);
    Task SaveAsync(Guid project, string branch, BranchNotes notes);
}
