using Avalonia.Controls;
using VSCodeCompanion.App.ViewModels;
namespace VSCodeCompanion.App.Views;
public partial class GitCompareWindow : Window
{
    public GitCompareWindow() { InitializeComponent();
         Closed += (_, _) => (DataContext as GitCompareViewModel)?.Close(); }
    public GitCompareWindow(GitCompareViewModel vm) : this() => DataContext = vm;
}
