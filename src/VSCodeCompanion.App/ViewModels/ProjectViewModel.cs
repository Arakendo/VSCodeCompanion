using CommunityToolkit.Mvvm.ComponentModel;
using VSCodeCompanion.Core;

namespace VSCodeCompanion.App.ViewModels;

public partial class ProjectViewModel : ObservableObject
{
    public ProjectViewModel(ProjectEntry entry)
    {
        Entry = entry;
        isFavorite = entry.IsFavorite;
        git = entry.Git;
    }

    public ProjectEntry Entry { get; }
    public string Name => Entry.Name;
    public bool HasNuGet => Technologies.Contains(".NET");
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DependencySummary), nameof(HasDependencyReport), nameof(DependencyFreshness))]
    private DependencyReport? dependencies;
    public string DependencyFreshness => Dependencies is { } report ? $"Checked {report.CheckedUtc.LocalDateTime:g} · May be stale" : "Not checked";
    public bool HasDependencyReport => Dependencies is not null;
    public string DependencySummary => Dependencies?.Summary ?? "Dependencies not checked";
    public string DirectoryPath => Entry.DirectoryPath;
    public bool HasFolderIssue => Entry.Availability != FolderAvailability.Available;
    public string ComponentsLabel => $"Components ({Components.Count})";
    public string AvailabilityLabel => Entry.Availability switch
    {
        FolderAvailability.Missing => "Folder missing",
        FolderAvailability.Inaccessible => "Folder inaccessible",
        FolderAvailability.Unknown => "Not checked yet",
        _ => "Folder available"
    };
    public string ScanLabel => Entry.ScannedUtc is { } time ? $"Components checked {time.LocalDateTime:g} · May be stale" : "Not inspected yet";
    public string LastOpenedLabel => Entry.LastOpenedUtc is { } time ? $"Last opened {time.LocalDateTime:g}" : "Not opened from Companion yet";
    public IReadOnlyList<string> Technologies => Entry.Technologies;
    public IReadOnlyList<string> Components => Entry.Components;
    public string TechnologyLabel => Technologies.Count > 1 ? "Mixed" : Technologies.FirstOrDefault() ?? "Other";
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Branch), nameof(GitSummary), nameof(GitDetail), nameof(GitFreshness), nameof(GitClean), nameof(GitChanged), nameof(GitUnavailable), nameof(GitCounts), nameof(GitCompactSummary), nameof(HasBranch), nameof(HasGitDetail))]
    private GitStatus git;
    public bool HasBranch => !string.IsNullOrEmpty(Branch);
    public bool HasGitDetail => !string.IsNullOrEmpty(GitDetail);
    public string GitCompactSummary
    {
        get
        {
            if (Git.Availability != GitAvailability.Available) return GitSummary;
            var counts = new List<string>();
            if (!Git.HasCommits) counts.Add("No commits");
            if (Git.StagedCount > 0) counts.Add($"{Git.StagedCount} staged");
            if (Git.ModifiedCount > 0) counts.Add($"{Git.ModifiedCount} modified");
            if (Git.UntrackedCount > 0) counts.Add($"{Git.UntrackedCount} untracked entries");
            if (Git.ConflictCount > 0) counts.Add($"{Git.ConflictCount} conflicts");
            return counts.Count == 0 ? GitSummary : string.Join(" · ", counts);
        }
    }
    public string GitCounts => Git.Availability == GitAvailability.Available
        ? $"{Git.StagedCount} staged · {Git.ModifiedCount} modified · {Git.UntrackedCount} untracked entries · {Git.ConflictCount} conflicts" : "";
    public string Branch => Git.IsDetached ? "Detached HEAD" : Git.Branch ?? "";
    public string GitDetail => Git.Error ?? "";
    public string GitFreshness => Git.CheckedUtc is { } time ? $"Checked {time.LocalDateTime:T}" : "Not checked yet";
    public bool GitClean => Git.Availability == GitAvailability.Available && Git.HasCommits && !Git.HasTrackedChanges && !Git.HasUntrackedFiles && !Git.HasConflicts;
    public bool GitChanged => Git.Availability == GitAvailability.Available && (Git.HasTrackedChanges || Git.HasUntrackedFiles || Git.HasConflicts);
    public bool GitUnavailable => Git.Availability == GitAvailability.Unavailable;
    public string GitSummary
    {
        get
        {
            var git = Git;
            if (git.Availability != GitAvailability.Available)
                return git.Availability switch
                {
                    GitAvailability.Checking => "Checking",
                    GitAvailability.NotRepository => "Not a repository",
                    _ => git.Error is null && git.CheckedUtc is null ? "Not checked" : "Unavailable"
                };
            var states = new List<string>();
            if (git.IsDetached) states.Add("Detached HEAD");
            if (!git.HasCommits) states.Add("No commits");
            if (git.HasConflicts) states.Add("Conflicts");
            if (git.HasTrackedChanges) states.Add("Modified");
            if (git.HasUntrackedFiles) states.Add("Untracked files");
            return states.Count == 0 ? "Clean" : string.Join(" · ", states);
        }
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FavoriteAction))]
    private bool isFavorite;
    public string FavoriteAction => IsFavorite ? "Remove from favorites" : "Add to favorites";
}

