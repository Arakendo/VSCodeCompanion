using VSCodeCompanion.App.Localization;
using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using VSCodeCompanion.Core;
namespace VSCodeCompanion.App.ViewModels;
public partial class GitFilesViewModel(string repository, HistoryCommit commit, IGitFilesReader reader) : LocalizedViewModel
{
    public string Title => commit.Subject;
    public string CommitLabel => commit.Id;
    public ObservableCollection<GitTreeEntry> Entries { get; } = [];
    [ObservableProperty] private GitTreeEntry? selectedEntry;
    [ObservableProperty] private bool isBusy;
    [ObservableProperty] private string folder = "/";
    [ObservableProperty] private string preview = Loc.Get("Files.Help");
    [ObservableProperty] private string status = Loc.Get("Files.Snapshot");
    [ObservableProperty] private string previewTitle = Loc.Get("Files.Preview");
    [ObservableProperty] private bool isPatch;
    private readonly List<(string Id, string Name)> parents = [];
    private string currentId = commit.Id;
    private readonly CancellationTokenSource lifetime = new();
    private bool previewLoading;
    public bool CanGoUp => parents.Count > 0 && !IsBusy;
    partial void OnIsBusyChanged(bool value) => OnPropertyChanged(nameof(CanGoUp));
    private async Task RunAsync(Func<Task> operation)
    {
        if (IsBusy) return;
        IsBusy = true;
        try { await operation(); Status = Loc.Get("Files.ReadOnly"); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or FormatException or ArgumentException or OperationCanceledException or TimeoutException or System.ComponentModel.Win32Exception)
        { Status = ex is OperationCanceledException ? Loc.Get("Compare.Cancelled") : ex.Message; if (previewLoading) Preview = Loc.Format("Files.Unavailable", Status); }
        finally { previewLoading = false; IsBusy = false; }
    }
    public Task InitializeAsync() => RunAsync(async () => Apply(await reader.TreeAsync(repository, currentId, lifetime.Token)));
    private void Apply(GitTreeEntry[] entries)
    {
        Entries.Clear(); foreach (var entry in entries) Entries.Add(entry);
        SelectedEntry = null;
        OnPropertyChanged(nameof(CanGoUp));
    }
    [RelayCommand] private Task OpenAsync() => RunAsync(async () =>
    {
        if (SelectedEntry is not { } entry) return;
        if (entry.IsDirectory)
        {
            var entries = await reader.TreeAsync(repository, entry.ObjectId, lifetime.Token);
            parents.Add((currentId, Folder)); currentId = entry.ObjectId;
            Folder += entry.Name + "/"; Apply(entries);
        }
        else
        {
            IsPatch = false; PreviewTitle = Folder + entry.Name; previewLoading = true; Preview = Loc.Get("Files.Loading");
            Preview = await reader.PreviewAsync(repository, entry, lifetime.Token);
        }
    });
    [RelayCommand] private Task UpAsync() => RunAsync(async () =>
    {
        if (parents.Count == 0) return;
        var parent = parents[^1];
        var entries = await reader.TreeAsync(repository, parent.Id, lifetime.Token);
        parents.RemoveAt(parents.Count - 1); currentId = parent.Id; Folder = parent.Name; Apply(entries);
    });
    [RelayCommand] private Task ShowPatchAsync() => RunAsync(async () =>
    {
        IsPatch = true; PreviewTitle = Loc.Get("Files.PatchTitle"); previewLoading = true; Preview = Loc.Get("Files.LoadingPatch");
        Preview = await reader.PatchAsync(repository, commit, lifetime.Token);
    });
    public void Cancel() => lifetime.Cancel();
}
