using VSCodeCompanion.App.Localization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Avalonia.Input.Platform;
using VSCodeCompanion.App.ViewModels;
using VSCodeCompanion.Core;

namespace VSCodeCompanion.App.Views;

public partial class MainWindow : Window
{
    private Guid? draggedFavorite;
    private Point favoritePress;
    private bool favoriteDragging;
    private Control? favoriteDropTarget;
    private void ClearFavoriteDrag()
    {
        favoriteDropTarget?.Classes.Remove("dropBefore");
        favoriteDropTarget?.Classes.Remove("dropAfter");
        favoriteDropTarget = null; draggedFavorite = null; favoriteDragging = false;
    }
    private Control? FavoriteRowAt(PointerEventArgs e) => ProjectList.GetRealizedContainers().OfType<Control>()
        .FirstOrDefault(c => { var point = e.GetPosition(c); return point.X >= 0 && point.Y >= 0 && point.X < c.Bounds.Width && point.Y < c.Bounds.Height; });
    private void FavoritePressed(object? sender, PointerPressedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel { FavoritesOnly: true, CanEdit: true } || !e.GetCurrentPoint(ProjectList).Properties.IsLeftButtonPressed) return;
        ClearFavoriteDrag();
        if (FavoriteRowAt(e)?.DataContext is ProjectViewModel project)
        { draggedFavorite = project.Entry.Id; favoritePress = e.GetPosition(ProjectList); }
    }
    private void FavoriteMoved(object? sender, PointerEventArgs e)
    {
        if (draggedFavorite is null) return;
        if (DataContext is not MainWindowViewModel { FavoritesOnly: true, CanEdit: true } || !e.GetCurrentPoint(ProjectList).Properties.IsLeftButtonPressed)
        { ClearFavoriteDrag(); e.Pointer.Capture(null); return; }
        var point = e.GetPosition(ProjectList);
        if (!favoriteDragging && Math.Abs(point.Y - favoritePress.Y) + Math.Abs(point.X - favoritePress.X) < 8) return;
        favoriteDragging = true; e.Pointer.Capture(ProjectList);
        favoriteDropTarget?.Classes.Remove("dropBefore"); favoriteDropTarget?.Classes.Remove("dropAfter");
        favoriteDropTarget = FavoriteRowAt(e);
        favoriteDropTarget?.Classes.Add(e.GetPosition(favoriteDropTarget).Y < favoriteDropTarget.Bounds.Height / 2 ? "dropBefore" : "dropAfter");
        e.Handled = true;
    }
    private async void FavoriteReleased(object? sender, PointerReleasedEventArgs e)
    {
        var id = draggedFavorite;
        var row = FavoriteRowAt(e);
        var drop = favoriteDragging && id is not null && row?.DataContext is ProjectViewModel;
        var after = row is not null && e.GetPosition(row).Y >= row.Bounds.Height / 2;
        ClearFavoriteDrag();
        if (!drop) return;
        e.Pointer.Capture(null); e.Handled = true;
        if (DataContext is MainWindowViewModel vm && row?.DataContext is ProjectViewModel target)
            await vm.MoveFavoriteAsync(id!.Value, target.Entry.Id, after);
    }
    private async void FavoriteUpClick(object? sender, RoutedEventArgs e)
    { if (DataContext is MainWindowViewModel vm) await vm.MoveSelectedFavoriteAsync(-1); }
    private async void FavoriteDownClick(object? sender, RoutedEventArgs e)
    { if (DataContext is MainWindowViewModel vm) await vm.MoveSelectedFavoriteAsync(1); }
    public async Task<bool> SaveWorkspaceNotesAsync()
    {
        foreach (var window in workspaceWindows.Values.ToArray())
        {
            if (window.DataContext is GitWorkspaceViewModel workspace && !await workspace.SaveAsync())
            { window.Activate(); return false; }
        }
        return true;
    }
    private INotesPublicationService? publicationService;
    private IGitFilesReader? filesReader;
    private IGitRepositoryReader? repositoryReader;
    private IBranchNotesStore? notesStore;
    private readonly Dictionary<Guid, GitWorkspaceWindow> workspaceWindows = [];
    private void GitWorkspaceClick(object? sender, RoutedEventArgs args)
    {
        if (DataContext is not MainWindowViewModel vm || vm.SelectedProject is not { } project || repositoryReader is null || notesStore is null) return;
        if (workspaceWindows.TryGetValue(project.Entry.Id, out var existing)) { existing.Activate(); return; }
        var window = new GitWorkspaceWindow(new GitWorkspaceViewModel(project.Entry.Id, project.Name, project.DirectoryPath, repositoryReader, notesStore), filesReader, publicationService);
        workspaceWindows[project.Entry.Id] = window;
        window.Closed += (_, _) => workspaceWindows.Remove(project.Entry.Id);
        window.Show(this);
    }
    private readonly Dictionary<Guid, ComponentsWindow> componentWindows = [];
    private readonly Dictionary<Guid, ManageProjectWindow> manageWindows = [];
    private void ComponentsClick(object? sender, RoutedEventArgs args)
    {
        if (DataContext is not MainWindowViewModel vm || vm.SelectedProject is not { } project) return;
        if (componentWindows.TryGetValue(project.Entry.Id, out var existing)) { existing.DataContext = project; existing.Activate(); return; }
        var window = new ComponentsWindow { DataContext = project };
        componentWindows[project.Entry.Id] = window;
        window.Closed += (_, _) => componentWindows.Remove(project.Entry.Id);
        window.Show(this);
    }
    private void ManageProjectClick(object? sender, RoutedEventArgs args)
    {
        if (DataContext is not MainWindowViewModel vm || vm.SelectedProject is not { } project) return;
        if (manageWindows.TryGetValue(project.Entry.Id, out var existing)) { existing.Activate(); return; }
        var window = new ManageProjectWindow(new ManageProjectViewModel(vm, project));
        manageWindows[project.Entry.Id] = window;
        window.Closed += (_, _) => manageWindows.Remove(project.Entry.Id);
        window.Show(this);
    }
    private void ClearSearchClick(object? sender, RoutedEventArgs args)
    {
        if (DataContext is not MainWindowViewModel vm) return;
        vm.SearchText = "";
        SearchBox.Focus();
    }
    private LogsWindow? logsWindow;
    private IGitOverviewReader? gitOverviewReader;
    private readonly Dictionary<string, GitOverviewWindow> gitWindows = new(ProjectPaths.Comparer);
    private void GitOverviewClick(object? sender, RoutedEventArgs args)
    {
        if (DataContext is not MainWindowViewModel vm || vm.SelectedProject is not { } project || gitOverviewReader is null) return;
        if (gitWindows.TryGetValue(project.DirectoryPath, out var existing)) { existing.Activate(); return; }
        var window = new GitOverviewWindow(new GitOverviewViewModel(project.Name, project.DirectoryPath, gitOverviewReader));
        gitWindows[project.DirectoryPath] = window;
        window.Closed += (_, _) => gitWindows.Remove(project.DirectoryPath);
        window.Show(this);
    }
    private IDependencyHealthReader? dependencyReader;
    private readonly Dictionary<string, DependencyWindow> dependencyWindows = new(ProjectPaths.Comparer);
    private void DependenciesClick(object? sender, RoutedEventArgs args)
    {
        if (DataContext is not MainWindowViewModel vm || vm.SelectedProject is not { } project || dependencyReader is null) return;
        if (dependencyWindows.TryGetValue(project.DirectoryPath, out var existing)) { existing.Activate(); return; }
        var window = new DependencyWindow(new DependencyHealthViewModel(project.Entry, dependencyReader, project.Dependencies,
            report => vm.SetDependencyReportAsync(project.DirectoryPath, report)));
        dependencyWindows[project.DirectoryPath] = window;
        window.Closed += (_, _) => dependencyWindows.Remove(project.DirectoryPath);
        window.Show(this);
    }
    private void LogsClick(object? sender, RoutedEventArgs args)
    {
        if (logsWindow is not null) { logsWindow.Activate(); return; }
        logsWindow = new LogsWindow { DataContext = DataContext };
        logsWindow.Closed += (_, _) => logsWindow = null;
        logsWindow.Show(this);
    }
    private async void CopyPathClick(object? sender, RoutedEventArgs args)
    {
        if (DataContext is not MainWindowViewModel vm || vm.SelectedProject is not { } selected) return;
        try
        {
            if (Clipboard is null) throw new InvalidOperationException(Loc.Get("Clipboard.Unavailable"));
            await Clipboard.SetTextAsync(selected.DirectoryPath);
            vm.StatusMessage = Loc.Get("Clipboard.Copied");
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.Runtime.InteropServices.ExternalException)
        {
            vm.Notice = Loc.Format("Clipboard.Failed", ex.Message);
        }
    }

    private async void LocateFolderClick(object? sender, RoutedEventArgs args)
    {
        if (DataContext is not MainWindowViewModel vm || !vm.CanEdit || vm.SelectedProject is not { } selected) return;
        try
        {
            var folders = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
            {
                Title = Loc.Format("Picker.Locate", selected.Name), AllowMultiple = false
            });
            if (folders.FirstOrDefault()?.TryGetLocalPath() is { } path)
                await vm.RelocateProjectAsync(selected.Entry.Id, path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            vm.Notice = Loc.Format("Picker.FolderFailed", ex.Message);
        }
    }

    private async void ChooseEditorClick(object? sender, RoutedEventArgs args)
    {
        if (DataContext is not MainWindowViewModel vm || !vm.CanEdit) return;
        try
        {
            var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = Loc.Get("Picker.Editor"), AllowMultiple = false,
                FileTypeFilter = [new FilePickerFileType(Loc.Get("Picker.Executable")) { Patterns = ["*.exe"] }]
            });
            if (files.FirstOrDefault()?.TryGetLocalPath() is { } path) vm.EditorExecutable = path;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            vm.Notice = Loc.Format("Picker.FileFailed", ex.Message);
        }
    }

    private async void AddProjectClick(object? sender, RoutedEventArgs args)
    {
        if (DataContext is not MainWindowViewModel vm || !vm.CanEdit) return;
        try
        {
            var folders = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
            {
                Title = Loc.Get("Picker.AddProject"), AllowMultiple = false
            });
            if (folders.FirstOrDefault()?.TryGetLocalPath() is { } path) await vm.AddProjectAsync(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            vm.Notice = Loc.Format("Picker.FolderFailed", ex.Message);
        }
    }

    public MainWindow(MainWindowViewModel viewModel, IDependencyHealthReader? dependencies = null, IGitOverviewReader? overviewReader = null, IGitRepositoryReader? repositories = null, IBranchNotesStore? notes = null, IGitFilesReader? files = null, INotesPublicationService? publication = null) : this()
    {
        DataContext = viewModel;
        dependencyReader = dependencies;
        gitOverviewReader = overviewReader;
        repositoryReader = repositories;
        notesStore = notes;
        filesReader = files;
        publicationService = publication;
    }

    public MainWindow()
    {
        InitializeComponent();
        Title = AppVersion.WindowTitle(Title);
        ProjectList.AddHandler(PointerPressedEvent, FavoritePressed, RoutingStrategies.Tunnel);
        ProjectList.AddHandler(PointerMovedEvent, FavoriteMoved, RoutingStrategies.Tunnel);
        ProjectList.AddHandler(PointerReleasedEvent, FavoriteReleased, RoutingStrategies.Tunnel);
        ProjectList.PointerCaptureLost += (_, e) => { if (e.Pointer.Captured != ProjectList) ClearFavoriteDrag(); };
        ProjectList.LayoutUpdated += (_, _) =>
        {
            if (DataContext is MainWindowViewModel vm)
                vm.SetVisibleProjects(ProjectList.GetRealizedContainers().Select(c => c.DataContext)
                    .OfType<ProjectViewModel>().Select(p => p.Entry.Id));
        };
        KeyDown += (_, args) =>
        {
            if (args.Key == Key.F && args.KeyModifiers == KeyModifiers.Control && DataContext is MainWindowViewModel viewModel)
            {
                viewModel.IsSettingsOpen = false;
                SearchBox.Focus();
                args.Handled = true;
            }
        };
    }
}

