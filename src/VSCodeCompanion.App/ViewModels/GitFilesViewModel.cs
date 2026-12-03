using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using VSCodeCompanion.Core;
namespace VSCodeCompanion.App.ViewModels;
public partial class GitFilesViewModel(string repository, HistoryCommit commit, IGitFilesReader reader) : ObservableObject
{
    public string Title => commit.Subject;
    public string CommitLabel => commit.Id;
    public ObservableCollection<GitTreeEntry> Entries { get; } = [];
    [ObservableProperty] private GitTreeEntry? selectedEntry;
    [ObservableProperty] private bool isBusy;
    [ObservableProperty] private string folder = "/";
    [ObservableProperty] private string preview = "Select a file and Open to preview its saved contents.";
    [ObservableProperty] private string status = "Read-only commit snapshot";
    [ObservableProperty] private string previewTitle = "Preview";
    [ObservableProperty] private bool isPatch;
    private readonly List<(string Id, string Name)> parents = [];
    private string currentId = commit.Id;
    private readonly CancellationTokenSource lifetime = new();
    public bool CanGoUp => parents.Count > 0 && !IsBusy;
    partial void OnIsBusyChanged(bool value) => OnPropertyChanged(nameof(CanGoUp));
    private async Task RunAsync(Func<Task> operation)
    {
        if (IsBusy) return;
        IsBusy = true;
        try { await operation(); Status = "Read-only snapshot · UTF-8 preview · no checkout performed"; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or FormatException or ArgumentException or OperationCanceledException or TimeoutException or System.ComponentModel.Win32Exception)
        { Status = ex is OperationCanceledException ? "Cancelled" : ex.Message; if (Preview.StartsWith("Loading", StringComparison.Ordinal)) Preview = "Preview unavailable. " + Status; }
        finally { IsBusy = false; }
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
            IsPatch = false; PreviewTitle = Folder + entry.Name; Preview = "Loading...";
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
        IsPatch = true; PreviewTitle = "Commit patch · compared with first parent (root: empty tree)"; Preview = "Loading patch...";
        Preview = await reader.PatchAsync(repository, commit, lifetime.Token);
    });
    public void Cancel() => lifetime.Cancel();
}
