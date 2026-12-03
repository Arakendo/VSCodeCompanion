using Avalonia.Controls;
using Avalonia.Interactivity;
using VSCodeCompanion.App.ViewModels;
namespace VSCodeCompanion.App.Views;
public partial class GitWorkspaceWindow : Window
{
    private bool closed;
    private bool closing;
    public GitWorkspaceWindow()
    {
        InitializeComponent();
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
    public GitWorkspaceWindow(GitWorkspaceViewModel vm) : this() => DataContext = vm;
    private void RemoveTaskClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: BranchTaskViewModel task } && DataContext is GitWorkspaceViewModel vm) vm.RemoveTaskCommand.Execute(task);
    }
}
