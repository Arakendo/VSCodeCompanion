using VSCodeCompanion.App.Localization;
using System.Diagnostics;
using Avalonia.Controls;
using Avalonia.Interactivity;
using VSCodeCompanion.App.ViewModels;

namespace VSCodeCompanion.App.Views;

public partial class DependencyWindow : Window
{
    public DependencyWindow()
    {
        InitializeComponent();

        Closed += (_, _) => (DataContext as DependencyHealthViewModel)?.Cancel();
    }
    public DependencyWindow(DependencyHealthViewModel viewModel) : this()
    {
        DataContext = viewModel;
    }
    private void AdvisoryClick(object? sender, RoutedEventArgs args)
    {
        if (sender is not Button { Tag: string url } || !Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme != "https") return;
        try { Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true }); }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        { if (DataContext is DependencyHealthViewModel vm) vm.Status = Loc.Format("Dependency.OpenFailed", ex.Message); }
    }
}
