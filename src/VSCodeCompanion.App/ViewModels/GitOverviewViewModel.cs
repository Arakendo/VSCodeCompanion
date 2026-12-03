using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using VSCodeCompanion.Core;

namespace VSCodeCompanion.App.ViewModels;

public partial class GitOverviewViewModel(string projectName, string path, IGitOverviewReader reader) : ObservableObject
{
    public string ProjectName => projectName;
    public string DirectoryPath => path;
    private CancellationTokenSource? cancellation;
    [ObservableProperty] private bool isChecking;
    [ObservableProperty] private bool hasError;
    [ObservableProperty] private string status = "Not checked";
    [ObservableProperty] private GitOverview? overview;
    public string Branch => Overview?.BranchLabel ?? "";
    public bool HasOverview => Overview is not null;
    public string Sync => Overview?.SyncLabel ?? "";
    public string Latest => Overview?.LatestCommit ?? "";
    public string Warnings => string.Join(Environment.NewLine, Overview?.Warnings ?? []);
    public string Freshness => Overview?.Status.CheckedUtc is { } time ? $"Checked {time.LocalDateTime:g}" : "";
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
        IsChecking = true; HasError = false; Status = "Reading local Git status and history...";
        try
        {
            var report = await Task.Run(() => reader.ReadAsync(path, source.Token), source.Token);
            source.Token.ThrowIfCancellationRequested();
            Overview = report;
            Status = report.Warnings.Length == 0 ? "Overview updated" : "Overview updated · partial results";
        }
        catch (OperationCanceledException) { HasError = true; Status = "Cancelled · previous results retained"; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or TimeoutException or FormatException or ArgumentException or System.ComponentModel.Win32Exception or InvalidOperationException)
        { HasError = true; Status = $"{ex.Message} Previous results, if any, are retained."; }
        finally { cancellation = null; IsChecking = false; }
    }
    [RelayCommand] public void Cancel() => cancellation?.Cancel();
}
