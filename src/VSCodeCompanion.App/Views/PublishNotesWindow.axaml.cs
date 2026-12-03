using Avalonia.Controls;
using Avalonia.Interactivity;
using VSCodeCompanion.App.ViewModels;
namespace VSCodeCompanion.App.Views;
public partial class PublishNotesWindow : Window
{
    public PublishNotesWindow()
    {
        InitializeComponent(); Title = AppVersion.WindowTitle(Title);
        Opened += async (_, _) => { if (DataContext is PublishNotesViewModel vm) await vm.PreviewAsync(); };
        Closed += (_, _) => (DataContext as PublishNotesViewModel)?.Cancel();
    }
    public PublishNotesWindow(PublishNotesViewModel vm) : this() => DataContext = vm;
    private void CloseClick(object? sender, RoutedEventArgs e) => Close();
}
