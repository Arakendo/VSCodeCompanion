using Avalonia.Controls;
using Avalonia.Interactivity;
using VSCodeCompanion.App.ViewModels;
namespace VSCodeCompanion.App.Views;
public partial class ImportNotesWindow : Window
{
    public ImportNotesWindow()
    {
        InitializeComponent();
        Opened += async (_, _) => { if (DataContext is ImportNotesViewModel vm) await vm.PreviewAsync(); };
        Closing += (_, e) => { if (DataContext is ImportNotesViewModel { IsBusy: true }) e.Cancel = true; };
        Closed += (_, _) => (DataContext as ImportNotesViewModel)?.Cancel();
    }
    public ImportNotesWindow(ImportNotesViewModel vm) : this() => DataContext = vm;
    private void CloseClick(object? sender, RoutedEventArgs e) => Close();
}
