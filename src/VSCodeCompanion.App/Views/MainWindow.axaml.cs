using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Avalonia.Input.Platform;
using VSCodeCompanion.App.ViewModels;
using VSCodeCompanion.Core;

namespace VSCodeCompanion.App.Views;

public partial class MainWindow : Window
{
    private void ClearSearchClick(object? sender, RoutedEventArgs args)
    {
        if (DataContext is not MainWindowViewModel vm) return;
        vm.SearchText = "";
        SearchBox.Focus();
    }
    private LogsWindow? logsWindow;
    private IDependencyHealthReader? dependencyReader;
    private readonly Dictionary<string, DependencyWindow> dependencyWindows = new(ProjectPaths.Comparer);
    private void DependenciesClick(object? sender, RoutedEventArgs args)
    {
        if (DataContext is not MainWindowViewModel vm || vm.SelectedProject is not { } project || dependencyReader is null) return;
        if (dependencyWindows.TryGetValue(project.DirectoryPath, out var existing)) { existing.Activate(); return; }
        var window = new DependencyWindow(new DependencyHealthViewModel(project.Entry, dependencyReader, project.Dependencies,
            report => vm.SetDependencyReport(project.DirectoryPath, report)));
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
            if (Clipboard is null) throw new InvalidOperationException("The clipboard is unavailable.");
            await Clipboard.SetTextAsync(selected.DirectoryPath);
            vm.StatusMessage = "Project path copied";
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.Runtime.InteropServices.ExternalException)
        {
            vm.Notice = $"Could not copy the path: {ex.Message}";
        }
    }

    private async void LocateFolderClick(object? sender, RoutedEventArgs args)
    {
        if (DataContext is not MainWindowViewModel vm || !vm.CanEdit || vm.SelectedProject is not { } selected) return;
        try
        {
            var folders = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
            {
                Title = $"Locate {selected.Name}", AllowMultiple = false
            });
            if (folders.FirstOrDefault()?.TryGetLocalPath() is { } path)
                await vm.RelocateProjectAsync(selected.Entry.Id, path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            vm.Notice = $"Folder picker could not complete: {ex.Message}";
        }
    }

    private async void ChooseEditorClick(object? sender, RoutedEventArgs args)
    {
        if (DataContext is not MainWindowViewModel vm || !vm.CanEdit) return;
        try
        {
            var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "Choose editor executable", AllowMultiple = false,
                FileTypeFilter = [new FilePickerFileType("Windows executable") { Patterns = ["*.exe"] }]
            });
            if (files.FirstOrDefault()?.TryGetLocalPath() is { } path) vm.EditorExecutable = path;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            vm.Notice = $"File picker could not complete: {ex.Message}";
        }
    }

    private async void AddProjectClick(object? sender, RoutedEventArgs args)
    {
        if (DataContext is not MainWindowViewModel vm || !vm.CanEdit) return;
        try
        {
            var folders = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
            {
                Title = "Add a project folder", AllowMultiple = false
            });
            if (folders.FirstOrDefault()?.TryGetLocalPath() is { } path) await vm.AddProjectAsync(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            vm.Notice = $"Folder picker could not complete: {ex.Message}";
        }
    }

    public MainWindow(MainWindowViewModel viewModel, IDependencyHealthReader? dependencies = null) : this()
    {
        DataContext = viewModel;
        dependencyReader = dependencies;
    }

    public MainWindow()
    {
        InitializeComponent();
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

