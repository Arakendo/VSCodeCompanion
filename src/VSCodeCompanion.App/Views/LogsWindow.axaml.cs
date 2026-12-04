using VSCodeCompanion.App.Localization;
using Avalonia.Controls;
using Avalonia.Interactivity;

namespace VSCodeCompanion.App.Views;

public partial class LogsWindow : Window
{
    public LogsWindow()
    {
        InitializeComponent();

        Opened += async (_, _) => await RefreshAsync();
    }

    private async void RefreshClick(object? sender, RoutedEventArgs args) => await RefreshAsync();

    private async Task RefreshAsync()
    {
        try { LogText.Text = await Program.Log.ReadAsync(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            LogText.Text = Loc.Format("Logs.ReadFailed", ex.Message);
        }
    }
}
