using VSCodeCompanion.App.Localization;
using Avalonia.Input.Platform;
using Avalonia.Controls;
using VSCodeCompanion.Core;
using Avalonia.Interactivity;
using VSCodeCompanion.App.ViewModels;
namespace VSCodeCompanion.App.Views;
public partial class GitWorkspaceWindow : Window
{
    private INotesPublicationService? publicationService;
    private async void ImportNotesClick(object? sender, RoutedEventArgs e)
    {
        if (publicationService is not INotesImportService imports || DataContext is not GitWorkspaceViewModel vm || vm.CaptureNotes() is not { } snapshot) return;
        if (!await vm.SaveAsync()) return;
        var model = new ImportNotesViewModel(vm.DirectoryPath, snapshot.BranchRef, snapshot.Notes, imports,
            notes => vm.ImportNotesAsync(snapshot.BranchRef, snapshot.Notes, notes));
        await new ImportNotesWindow(model).ShowDialog(this);
    }
    private async void PublishNotesClick(object? sender, RoutedEventArgs e)
    {
        if (publicationService is null || DataContext is not GitWorkspaceViewModel vm || vm.CaptureNotes() is not { } snapshot) return;
        if (!await vm.SaveAsync()) return;
        var model = new PublishNotesViewModel(vm.DirectoryPath, snapshot.BranchRef, snapshot.Notes, publicationService,
            status => vm.PublicationStatus = status);
        await new PublishNotesWindow(model).ShowDialog(this);
    }
    private async void BranchSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (DataContext is not GitWorkspaceViewModel vm || vm.IsBusy || e.AddedItems.Count == 0 || e.AddedItems[0] is not RepositoryBranch branch) return;
        vm.SelectedBranch = branch;
        await vm.InspectCommand.ExecuteAsync(null);
    }
    private GitCompareViewModel? changes;
    private GridLength notesWidth = new(300);
    private void ToggleNotesClick(object? sender, RoutedEventArgs e)
    {
        if (NotesSurface.IsVisible)
        {
            notesWidth = WorkspaceGrid.ColumnDefinitions[4].Width;
            WorkspaceGrid.ColumnDefinitions[4].MinWidth = 0;
            WorkspaceGrid.ColumnDefinitions[4].Width = new GridLength(0);
            WorkspaceGrid.ColumnDefinitions[3].Width = new GridLength(0);
            NotesSurface.IsVisible = NotesSplitter.IsVisible = false;
        }
        else
        {
            WorkspaceGrid.ColumnDefinitions[4].MinWidth = 240;
            WorkspaceGrid.ColumnDefinitions[4].Width = notesWidth;
            WorkspaceGrid.ColumnDefinitions[3].Width = new GridLength(4);
            NotesSurface.IsVisible = NotesSplitter.IsVisible = true;
        }
    }
    private async void CopyCommitClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not GitWorkspaceViewModel vm || vm.SelectedCommit is not { } selected) return;
        try
        {
            if (Clipboard is null) throw new InvalidOperationException(Loc.Get("Clipboard.Unavailable"));
            await Clipboard.SetTextAsync(selected.Commit.Id);
            vm.Status = Loc.Get("Workspace.HashCopied");
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.Runtime.InteropServices.ExternalException)
        { vm.Status = ex.Message; }
    }
    private GridLength inspectorHeight = new(220);
    private void ToggleInspectorClick(object? sender, RoutedEventArgs e)
    {
        if (CommitInspector.IsVisible)
        {
            inspectorHeight = HistoryPanel.RowDefinitions[3].Height;
            CommitInspector.IsVisible = InspectorSplitter.IsVisible = false;
            HistoryPanel.RowDefinitions[3].Height = new GridLength(0);
            HistoryPanel.RowDefinitions[2].Height = new GridLength(0);
        }
        else
        {
            HistoryPanel.RowDefinitions[3].Height = inspectorHeight;
            HistoryPanel.RowDefinitions[2].Height = new GridLength(4);
            CommitInspector.IsVisible = InspectorSplitter.IsVisible = true;
        }
    }
    private IGitFilesReader? filesReader;
    private void CompareClick(object? sender, RoutedEventArgs e)
    {
        if (filesReader is not IGitComparisonReader comparisons || DataContext is not GitWorkspaceViewModel vm) return;
        var model = new GitCompareViewModel(vm.DirectoryPath, comparisons) { To = vm.SelectedCommit?.Commit.Id ?? "HEAD" };
        new GitCompareWindow(model).Show(this);
    }
    private void BrowseCommitClick(object? sender, RoutedEventArgs e)
    {
        if (filesReader is null || DataContext is not GitWorkspaceViewModel vm || vm.SelectedCommit is not { } selected) return;
        new GitFilesWindow(new GitFilesViewModel(vm.DirectoryPath, selected.Commit, filesReader)).Show(this);
    }
    private async void ViewDiffClick(object? sender, RoutedEventArgs e)
    {
        if (filesReader is null || DataContext is not GitWorkspaceViewModel vm || vm.SelectedCommit is not { } selected) return;
        if (filesReader is IGitComparisonReader comparisons)
        {
            var model = new GitCompareViewModel(vm.DirectoryPath, comparisons)
            { From = selected.Commit.Parents.FirstOrDefault() ?? "(empty tree)", To = selected.Commit.Id };
            new GitCompareWindow(model).Show(this);
            await model.CompareCommand.ExecuteAsync(null);
        }
    }
    private bool closed;
    private async void NavigateParentClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: string id } && DataContext is GitWorkspaceViewModel vm)
        {
            await vm.NavigateParentCommand.ExecuteAsync(id);
            if (vm.SelectedHistoryItem is { } selected) HistoryList.ScrollIntoView(selected);
        }
    }
    private async void PopoutScratchpadClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is GitWorkspaceViewModel vm)
            await new ScratchpadWindow(vm).ShowDialog(this);
    }
    private bool closing;
    public GitWorkspaceWindow()
    {
        InitializeComponent();
        NotesPanel.RowDefinitions[4].MinHeight = 60;
        NotesPanel.RowDefinitions[6].MinHeight = 90;


        WorkspaceTabs.SelectionChanged += async (_, e) =>
        {
            if (e.Source == WorkspaceTabs && WorkspaceTabs.SelectedIndex == 1 && changes is not null && !changes.IsBusy)
                await changes.CompareCommand.ExecuteAsync(null);
        };
        Closed += (_, _) => changes?.Close();

        Opened += async (_, _) => { if (DataContext is GitWorkspaceViewModel vm) await vm.RefreshAsync(); };
        Closing += async (_, e) =>
        {
            if (closed) return;
            e.Cancel = true;
            if (closing || DataContext is not GitWorkspaceViewModel vm) return;
            closing = true; IsEnabled = false;
            if (await vm.CloseAsync()) { closed = true; Close(); }
            else { closing = false; IsEnabled = true; }
        };
    }
    public GitWorkspaceWindow(GitWorkspaceViewModel vm, IGitFilesReader? files = null, INotesPublicationService? publication = null) : this()
    {
        DataContext = vm; filesReader = files; publicationService = publication;
        if (files is IGitComparisonReader reader) changes = new GitCompareViewModel(vm.DirectoryPath, reader, workingOnly: true);
        ChangesPanel.DataContext = changes;
    }
    private void RemoveTaskClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: BranchTaskViewModel task } && DataContext is GitWorkspaceViewModel vm) vm.RemoveTaskCommand.Execute(task);
    }
}
