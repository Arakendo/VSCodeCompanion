using VSCodeCompanion.App.Localization;
using CommunityToolkit.Mvvm.ComponentModel;
using VSCodeCompanion.Core;

namespace VSCodeCompanion.App.ViewModels;

public partial class ProjectViewModel : LocalizedViewModel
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
    public string DependencyFreshness => Dependencies is { } report ? Loc.Format("Project.DependencyChecked", report.CheckedUtc.LocalDateTime) : Loc.Get("Main.NotChecked");
    public bool HasDependencyReport => Dependencies is not null;
    public string DependencySummary => Dependencies is { } report ? DependencyLabels.Summary(report) : Loc.Get("Project.DependenciesUnchecked");
    public string DirectoryPath => Entry.DirectoryPath;
    public bool HasFolderIssue => Entry.Availability != FolderAvailability.Available;
    public string ComponentsLabel => Loc.Format("Project.ComponentsCount", Components.Count);
    public string AvailabilityLabel => Entry.Availability switch
    {
        FolderAvailability.Missing => Loc.Get("Project.Missing"),
        FolderAvailability.Inaccessible => Loc.Get("Project.Inaccessible"),
        FolderAvailability.Unknown => Loc.Get("Project.Unchecked"),
        _ => Loc.Get("Project.Available")
    };
    public string ScanLabel => Entry.ScannedUtc is { } time ? Loc.Format("Project.ComponentsChecked", time.LocalDateTime) : Loc.Get("Project.Uninspected");
    public string LastOpenedLabel => Entry.LastOpenedUtc is { } time ? Loc.Format("Project.OpenedDate", time.LocalDateTime) : Loc.Get("Project.Unopened");
    public IReadOnlyList<string> Technologies => Entry.Technologies;
    public IReadOnlyList<string> Components => Entry.Components;
    public string TechnologyLabel => Technologies.Count > 1 ? Loc.Get("Project.Mixed") : Technologies.FirstOrDefault() ?? Loc.Get("Project.Other");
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
            if (!Git.HasCommits) counts.Add(Loc.Get("Option.NoCommits"));
            if (Git.StagedCount > 0) counts.Add(Loc.Format("Git.StagedCount", Git.StagedCount));
            if (Git.ModifiedCount > 0) counts.Add(Loc.Format("Git.ModifiedCount", Git.ModifiedCount));
            if (Git.UntrackedCount > 0) counts.Add(Loc.Format("Git.UntrackedCount", Git.UntrackedCount));
            if (Git.ConflictCount > 0) counts.Add(Loc.Format("Git.ConflictCount", Git.ConflictCount));
            return counts.Count == 0 ? GitSummary : string.Join(" · ", counts);
        }
    }
    public string GitCounts => Git.Availability == GitAvailability.Available
        ? Loc.Format("Git.Counts", Git.StagedCount, Git.ModifiedCount, Git.UntrackedCount, Git.ConflictCount) : "";
    public string Branch => Git.IsDetached ? Loc.Get("Option.DetachedHead") : Git.Branch ?? "";
    public string GitDetail => Git.Error ?? "";
    public string GitFreshness => Git.CheckedUtc is { } time ? Loc.Format("Git.CheckedTime", time.LocalDateTime) : Loc.Get("Project.Unchecked");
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
                    GitAvailability.Checking => Loc.Get("Git.Checking"),
                    GitAvailability.NotRepository => Loc.Get("Option.NotRepository"),
                    _ => git.Error is null && git.CheckedUtc is null ? Loc.Get("Main.NotChecked") : Loc.Get("Option.Unavailable")
                };
            var states = new List<string>();
            if (git.IsDetached) states.Add(Loc.Get("Option.DetachedHead"));
            if (!git.HasCommits) states.Add(Loc.Get("Option.NoCommits"));
            if (git.HasConflicts) states.Add(Loc.Get("Option.Conflicts"));
            if (git.HasTrackedChanges) states.Add(Loc.Get("Option.Modified"));
            if (git.HasUntrackedFiles) states.Add(Loc.Get("Git.UntrackedFiles"));
            return states.Count == 0 ? Loc.Get("Option.Clean") : string.Join(" · ", states);
        }
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FavoriteAction))]
    private bool isFavorite;
    public string FavoriteAction => IsFavorite ? Loc.Get("Project.FavoriteRemove") : Loc.Get("Project.FavoriteAdd");
}

