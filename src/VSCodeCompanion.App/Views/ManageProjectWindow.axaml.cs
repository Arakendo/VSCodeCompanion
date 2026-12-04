using VSCodeCompanion.App.Localization;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using VSCodeCompanion.App.ViewModels;
namespace VSCodeCompanion.App.Views;
public partial class ManageProjectWindow : Window
{
    public ManageProjectWindow() { InitializeComponent();  }
    public ManageProjectWindow(ManageProjectViewModel vm) : this()
    {
        DataContext = vm;
        vm.Removed += Close;
        Closed += (_, _) => { vm.Removed -= Close; vm.Dispose(); };
    }
    private async void LocateClick(object? sender, RoutedEventArgs args)
    {
        if (DataContext is not ManageProjectViewModel vm || !vm.CanEdit) return;
        try
        {
            var folders = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions { Title = Loc.Format("Picker.Locate", vm.Project.Name), AllowMultiple = false });
            if (folders.FirstOrDefault()?.TryGetLocalPath() is { } path) await vm.LocateAsync(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        { vm.Status = Loc.Format("Picker.FolderFailed", ex.Message); }
    }
}
