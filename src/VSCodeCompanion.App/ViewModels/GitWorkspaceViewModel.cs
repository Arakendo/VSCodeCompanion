using VSCodeCompanion.App.Localization;
using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using VSCodeCompanion.Core;
namespace VSCodeCompanion.App.ViewModels;

public sealed record RemoteBranchGroup(string Name, RepositoryBranch[] Branches);
public sealed record HistoryDisplayItem(GraphRow? Row)
{
    public bool IsCommit => Row is not null;
}
public partial class BranchTaskViewModel : ObservableObject
{
    public Guid Id { get; init; } = Guid.NewGuid();
    [ObservableProperty] private string text = "";
    [ObservableProperty] private bool done;
}
public partial class GitWorkspaceViewModel(Guid projectId, string projectName, string path, IGitRepositoryReader reader, IBranchNotesStore store) : LocalizedViewModel
{
    public (string BranchRef, BranchNotes Notes)? CaptureNotes() => CanEditNotes && notesBranch is not null
        ? (notesBranch, new BranchNotes(Scratchpad, Tasks.Select(t => new BranchTask(t.Id, t.Text, t.Done)).ToArray())) : null;
    [ObservableProperty] private string publicationStatus = Loc.Get("Notes.Unchecked");
    public async Task<string> ImportNotesAsync(string branch, BranchNotes expected, BranchNotes imported)
    {
        pendingSave?.Cancel();
        await saveGate.WaitAsync();
        var importing = false;
        try
        {
            if (store is not IBranchNotesImportStore imports) throw new IOException(Loc.Get("Validation.ImportStore"));
            var snapshot = CaptureNotes();
            if (IsBusy || lifetime.IsCancellationRequested || snapshot is null || snapshot.Value.BranchRef != branch ||
                System.Text.Json.JsonSerializer.Serialize(snapshot.Value.Notes) != System.Text.Json.JsonSerializer.Serialize(expected))
                throw new IOException(Loc.Get("Validation.ImportChanged"));
            importing = true; IsBusy = true; CanEditNotes = false;
            var recovery = await imports.ImportAsync(projectId, branch, expected, imported);
            loadingNotes = true;
            try
            {
                Scratchpad = imported.Scratchpad; Tasks.Clear();
                foreach (var task in imported.Tasks) AddTaskModel(task);
                NotifyTasks(); dirty = false; NewTaskText = "";
                NotesStatus = Loc.Get("Notes.Imported");
                PublicationStatus = Loc.Get("Notes.ImportedPublication");
            }
            finally { loadingNotes = false; }
            return recovery;
        }
        finally { if (importing) { IsBusy = false; CanEditNotes = true; } saveGate.Release(); }
    }
    public string ProjectName => projectName;
    public string DirectoryPath => path;
    [ObservableProperty] private bool isBusy;
    [ObservableProperty] private string status = Loc.Get("Workspace.Loading");
    [ObservableProperty] private string current = "";
    [ObservableProperty] private string search = "";
    [ObservableProperty] private RepositoryBranch? selectedBranch;
    [ObservableProperty] private GraphRow? selectedCommit;
    [ObservableProperty] private string scratchpad = "";
    [ObservableProperty] private string newTaskText = "";
    [ObservableProperty] private string notesStatus = "";
    [ObservableProperty] private bool canEditNotes;
    [ObservableProperty] private string inspectedBranch = "";
    public ObservableCollection<RepositoryBranch> Branches { get; } = [];
    public RepositoryBranch[] LocalBranches => Branches.Where(b => b.IsLocal).ToArray();
    public RepositoryBranch[] RemoteBranches => Branches.Where(b => !b.IsLocal && b.SymbolicTarget is null).ToArray();
    public RemoteBranchGroup[] RemoteGroups => RemoteBranches.GroupBy(b => b.Remote).Select(g => new RemoteBranchGroup(g.Key, g.ToArray())).ToArray();
    public string RemoteGroupsHeading => Loc.Format("Workspace.RemoteGroups", RemoteGroups.Length);
    public double GraphWidth => Math.Max(1, History.FirstOrDefault()?.Width ?? 1) * 20 + 24;
    public ObservableCollection<HistoryDisplayItem> HistoryItems { get; } = [];
    [ObservableProperty] private HistoryDisplayItem? selectedHistoryItem;
    partial void OnSelectedHistoryItemChanged(HistoryDisplayItem? value) { if (value?.Row is { } row) SelectedCommit = row; }
    partial void OnSelectedCommitChanged(GraphRow? value)
    {
        SelectedHistoryItem = HistoryItems.FirstOrDefault(i => i.Row == value && i.IsCommit);
        OnPropertyChanged(nameof(ParentSummary));
    }
    public string ParentSummary => Loc.Format(SelectedCommit?.Commit.Parents.Length > 1 ? "Workspace.MergeParents" : "Workspace.Parents", SelectedCommit?.Commit.Parents.Length ?? 0);
    [RelayCommand] private async Task NavigateParentAsync(string id)
    {
        while (!History.Any(r => r.Commit.Id == id) && CanLoadMore) await LoadMoreAsync();
        if (History.FirstOrDefault(r => r.Commit.Id == id) is { } parent) SelectedCommit = parent;
        else Status = Loc.Get("Workspace.ParentNotLoaded");
    }
    public double TaskProgress => Tasks.Count == 0 ? 0 : 100.0 * Tasks.Count(t => t.Done) / Tasks.Count;
    [ObservableProperty] private bool showCompletedTasks = true;
    public BranchTaskViewModel[] ActiveTasks => Tasks.Where(t => !t.Done).ToArray();
    public BranchTaskViewModel[] CompletedTasks => Tasks.Where(t => t.Done).ToArray();
    public bool HasCompletedTasks => Tasks.Any(t => t.Done);
    public string LocalHeading => Loc.Format("Workspace.Local", LocalBranches.Length);
    public string RemoteHeading => Loc.Format("Workspace.Remote", RemoteBranches.Length);
    public string BranchSummary => Loc.Format("Workspace.BranchCount", allBranches.Count(b => b.IsLocal));
    public ObservableCollection<GraphRow> History { get; } = [];
    public ObservableCollection<BranchTaskViewModel> Tasks { get; } = [];
    private RepositoryBranch[] allBranches = [];
    private RepositoryTag[] tags = [];
    private string? currentHead;
    private string? notesBranch;
    private string? tip;
    private int limit = 100;
    private bool loadingNotes;
    private bool dirty;
    private CancellationTokenSource? pendingSave;
    private readonly SemaphoreSlim saveGate = new(1, 1);
    private readonly CancellationTokenSource lifetime = new();
    public bool CanLoadMore => !IsBusy && History.Count == limit && limit < 2000;
    public string TaskSummary => $"{Tasks.Count(t => t.Done)} / {Tasks.Count}";
    public bool NoTasks => Tasks.Count == 0;
    public bool HasUnloadedParents => History.SelectMany(r => r.Commit.Parents).Except(History.Select(r => r.Commit.Id)).Any();
    public string HistoryBoundary => HasUnloadedParents ? Loc.Get("Workspace.Continuation") : History.Count == 0 ? Loc.Get("Option.NoCommits") : Loc.Get("Workspace.Beginning");
    private void NotifyTasks() { OnPropertyChanged(nameof(TaskSummary)); OnPropertyChanged(nameof(NoTasks)); OnPropertyChanged(nameof(TaskProgress)); OnPropertyChanged(nameof(HasCompletedTasks)); OnPropertyChanged(nameof(ActiveTasks)); OnPropertyChanged(nameof(CompletedTasks)); }
    public string HistorySummary => Loc.Format("Workspace.Commits", History.Count);
    partial void OnIsBusyChanged(bool value) => OnPropertyChanged(nameof(CanLoadMore));
    partial void OnSearchChanged(string value) => Filter();
    private void Filter()
    {
        var selected = SelectedBranch;
        Branches.Clear();
        foreach (var branch in allBranches.Where(b => b.Name.Contains(Search, StringComparison.OrdinalIgnoreCase))) Branches.Add(branch);
        SelectedBranch = Branches.FirstOrDefault(b => b.Ref == selected?.Ref);
        foreach (var name in new[] { nameof(LocalBranches), nameof(RemoteBranches), nameof(LocalHeading), nameof(RemoteHeading), nameof(BranchSummary), nameof(RemoteGroups), nameof(RemoteGroupsHeading) }) OnPropertyChanged(name);
    }
    partial void OnScratchpadChanged(string value) => Changed();
    private void Changed()
    {
        if (loadingNotes || !CanEditNotes) return;
        dirty = true; NotesStatus = Loc.Get("Notes.Unsaved"); PublicationStatus = Loc.Get("Notes.Changed");
        pendingSave?.Cancel();
        var cancellation = new CancellationTokenSource();
        pendingSave = cancellation;
        _ = AutoSaveAsync(cancellation);
    }
    private async Task AutoSaveAsync(CancellationTokenSource cancellation)
    {
        try { await Task.Delay(650, cancellation.Token); await SaveAsync(); }
        catch (OperationCanceledException) { }
        finally { if (ReferenceEquals(pendingSave, cancellation)) pendingSave = null; cancellation.Dispose(); }
    }
    public async Task<bool> SaveAsync()
    {
        await saveGate.WaitAsync();
        try
        {
            if (!dirty || notesBranch is null) return true;
            var branch = notesBranch;
            var snapshot = new BranchNotes(Scratchpad, Tasks.Select(t => new BranchTask(t.Id, t.Text, t.Done)).ToArray());
            dirty = false; NotesStatus = Loc.Get("Notes.Saving");
            try { await store.SaveAsync(projectId, branch, snapshot); NotesStatus = dirty ? Loc.Get("Notes.Unsaved") : Loc.Get("Notes.Saved"); return true; }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
            { dirty = true; NotesStatus = Loc.Format("Notes.SaveFailed", ex.Message); return false; }
        }
        finally { saveGate.Release(); }
    }
    [RelayCommand] private async Task SaveNotesAsync() => await SaveAsync();
    [RelayCommand] private void AddTask()
    {
        if (!CanEditNotes || string.IsNullOrWhiteSpace(NewTaskText)) return;
        AddTaskModel(new(Guid.NewGuid(), NewTaskText.Trim(), false)); NewTaskText = ""; Changed();
    }
    [RelayCommand] private void RemoveTask(BranchTaskViewModel task) { if (CanEditNotes) { Tasks.Remove(task); NotifyTasks(); Changed(); } }
    private void AddTaskModel(BranchTask task)
    {
        var vm = new BranchTaskViewModel { Id = task.Id, Text = task.Text, Done = task.Done };
        vm.PropertyChanged += (_, args) => { if (args.PropertyName == nameof(BranchTaskViewModel.Done)) NotifyTasks(); Changed(); }; Tasks.Add(vm); NotifyTasks();
    }
    [RelayCommand] public async Task RefreshAsync()
    {
        if (IsBusy) return;
        IsBusy = true;
        try
        {
            if (!await SaveAsync()) return;
            var snapshot = await reader.ReadAsync(path, lifetime.Token);
            Current = snapshot.Current;
            allBranches = snapshot.Branches; tags = snapshot.Tags; currentHead = snapshot.Head;
            Filter();
            SelectedBranch = allBranches.FirstOrDefault(b => b.Ref == notesBranch) ?? allBranches.FirstOrDefault(b => b.IsCurrent);
            await InspectCoreAsync(SelectedBranch, snapshot.Head);
        }
        catch (Exception ex) when (IsExpected(ex)) { Status = ex.Message; }
        finally { IsBusy = false; }
    }
    [RelayCommand] private async Task InspectAsync()
    {
        if (IsBusy || SelectedBranch is null) return;
        IsBusy = true;
        try { if (await SaveAsync()) await InspectCoreAsync(SelectedBranch, null); }
        catch (Exception ex) when (IsExpected(ex)) { Status = ex.Message; }
        finally { IsBusy = false; }
    }
    private async Task InspectCoreAsync(RepositoryBranch? branch, string? head)
    {
        CanEditNotes = false; loadingNotes = true;
        try
        {
            // Clear the editor before loading so failed reads cannot overwrite existing notes.
            PublicationStatus = Loc.Get("Notes.Unchecked"); notesBranch = null; Scratchpad = ""; Tasks.Clear(); NotifyTasks(); History.Clear(); HistoryItems.Clear(); SelectedCommit = null;
            InspectedBranch = branch?.Name ?? Loc.Get("Option.DetachedHead");
            tip = string.IsNullOrEmpty(branch?.Tip) ? head : branch.Tip;
            if (branch?.IsLocal == true)
            {
                var notes = await store.LoadAsync(projectId, branch.Ref);
                Scratchpad = notes.Scratchpad;
                foreach (var task in notes.Tasks) AddTaskModel(task);
                notesBranch = branch.Ref; CanEditNotes = true; NotesStatus = Loc.Get("Notes.Associated");
            }
            else NotesStatus = Loc.Get("Notes.LocalOnly");
            limit = 100;
            await LoadHistoryAsync();
        }
        finally { loadingNotes = false; }
    }
    private async Task LoadHistoryAsync()
    {
        var commits = tip is null ? [] : await reader.HistoryAsync(path, tip, limit, lifetime.Token);
        var selected = SelectedCommit?.Commit.Id;
        History.Clear();
        HistoryItems.Clear();
        foreach (var row in GitGraphLayout.Build(commits))
        {
            var refs = allBranches.Where(b => b.Tip == row.Commit.Id && b.SymbolicTarget is null)
                .Select(b => new CommitReference(b.Name, b.Ref, false, !b.IsLocal, false))
                .Concat(tags.Where(t => t.Tip == row.Commit.Id).Select(t => new CommitReference(t.Ref[10..], t.Ref, true, false, false))).ToList();
            if (currentHead == row.Commit.Id) refs.Insert(0, new("HEAD", "HEAD", false, false, true));
            var decorated = row with { References = refs.ToArray() };
            History.Add(decorated); HistoryItems.Add(new(decorated));
        }
        HistoryItems.Add(new(null));
        OnPropertyChanged(nameof(GraphWidth));
        SelectedCommit = History.FirstOrDefault(r => r.Commit.Id == selected) ?? History.FirstOrDefault();
        Status = commits.Length == 0 ? Loc.Get("Workspace.NoCommitsYet") : Loc.Get("Workspace.ReadOnly");
        OnPropertyChanged(nameof(HistorySummary)); OnPropertyChanged(nameof(HistoryBoundary)); OnPropertyChanged(nameof(HasUnloadedParents)); OnPropertyChanged(nameof(CanLoadMore));
    }
    [RelayCommand] private async Task LoadMoreAsync()
    {
        if (!CanLoadMore) return;
        IsBusy = true;
        try { limit = Math.Min(2000, limit + 100); await LoadHistoryAsync(); }
        catch (Exception ex) when (IsExpected(ex)) { Status = ex.Message; }
        finally { IsBusy = false; }
    }
    public async Task<bool> CloseAsync()
    {
        pendingSave?.Cancel();
        if (!await SaveAsync()) return false;
        lifetime.Cancel(); return true;
    }
    private static bool IsExpected(Exception ex) => ex is IOException or UnauthorizedAccessException or FormatException or InvalidOperationException or OperationCanceledException or TimeoutException or System.Text.Json.JsonException or System.ComponentModel.Win32Exception;
}
