using Avalonia.Controls;
using VSCodeCompanion.App.ViewModels;

namespace VSCodeCompanion.App.Views;

public partial class GitOverviewWindow : Window
{
    public GitOverviewWindow()
    {
        InitializeComponent();
        Title = AppVersion.WindowTitle(Title);
        Opened += async (_, _) => { if (DataContext is GitOverviewViewModel vm) await vm.RefreshAsync(); };
        Closed += (_, _) => (DataContext as GitOverviewViewModel)?.Cancel();
    }
    public GitOverviewWindow(GitOverviewViewModel viewModel) : this() => DataContext = viewModel;
}
