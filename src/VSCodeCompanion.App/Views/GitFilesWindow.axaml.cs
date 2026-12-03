using Avalonia.Controls;
using VSCodeCompanion.App.ViewModels;
namespace VSCodeCompanion.App.Views;
public partial class GitFilesWindow : Window
{
    private bool initialPatch;
    public GitFilesWindow()
    {
        InitializeComponent();
        Title = AppVersion.WindowTitle(Title);
        Opened += async (_, _) => { if (DataContext is GitFilesViewModel vm) { await vm.InitializeAsync(); if (initialPatch) await vm.ShowPatchCommand.ExecuteAsync(null); } };
        Closed += (_, _) => (DataContext as GitFilesViewModel)?.Cancel();
    }
    public GitFilesWindow(GitFilesViewModel vm, bool showPatch = false) : this() { DataContext = vm; initialPatch = showPatch; }
}
