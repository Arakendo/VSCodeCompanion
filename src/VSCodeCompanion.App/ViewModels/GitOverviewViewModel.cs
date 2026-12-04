using VSCodeCompanion.App.Localization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using VSCodeCompanion.Core;

namespace VSCodeCompanion.App.ViewModels;

public partial class GitOverviewViewModel(string projectName, string path, IGitOverviewReader reader) : LocalizedViewModel
{
    public string ProjectName => projectName;
    public string DirectoryPath => path;
    private CancellationTokenSource? cancellation;
    [ObservableProperty] private bool isChecking;
    [ObservableProperty] private bool hasError;
    [ObservableProperty] private string status = Loc.Get("Main.NotChecked");
    [ObservableProperty] private GitOverview? overview;
    public string Branch => Overview is { } o ? o.Status.IsDetached ? Loc.Get("Option.DetachedHead") : o.Status.Branch ?? Loc.Get("Overview.UnknownBranch") : "";
    public bool HasOverview => Overview is not null;
    public string Sync => Overview is { } o ? GitLabels.Sync(o.Status) : "";
    public string Latest => Overview is { } o ? o.Commits.FirstOrDefault() is { } c ? $"{c.Subject} — {c.Byline}" : Loc.Get(o.Status.HasCommits ? "Overview.NoLatest" : "Workspace.NoCommitsYet") : "";
    public string Warnings => string.Join(Environment.NewLine, Overview?.Warnings ?? []);
    public string Freshness => Overview?.Status.CheckedUtc is { } time ? Loc.Format("Overview.Checked", time.LocalDateTime) : "";
    public GitChange[] Changes => Overview?.Changes ?? [];
    public GitCommit[] Commits => Overview?.Commits ?? [];
    public bool NoChanges => Overview is not null && Changes.Length == 0;
    public bool NoCommits => Overview is not null && !Overview.Status.HasCommits;
    partial void OnOverviewChanged(GitOverview? value)
    {
        foreach (var name in new[] { nameof(HasOverview), nameof(Branch), nameof(Sync), nameof(Latest), nameof(Warnings), nameof(Freshness), nameof(Changes), nameof(Commits), nameof(NoChanges), nameof(NoCommits) }) OnPropertyChanged(name);
    }
    [RelayCommand]
    public async Task RefreshAsync()
    {
        if (IsChecking) return;
        using var source = new CancellationTokenSource();
        cancellation = source;
        IsChecking = true; HasError = false; Status = Loc.Get("Overview.Reading");
        try
        {
            var report = await Task.Run(() => reader.ReadAsync(path, source.Token), source.Token);
            source.Token.ThrowIfCancellationRequested();
            Overview = report;
            Status = report.Warnings.Length == 0 ? Loc.Get("Overview.Updated") : Loc.Get("Overview.Partial");
        }
        catch (OperationCanceledException) { HasError = true; Status = Loc.Get("Overview.Cancelled"); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or TimeoutException or FormatException or ArgumentException or System.ComponentModel.Win32Exception or InvalidOperationException)
        { HasError = true; Status = Loc.Format("Overview.Failed", ex.Message); }
        finally { cancellation = null; IsChecking = false; }
    }
    [RelayCommand] public void Cancel() => cancellation?.Cancel();
}
