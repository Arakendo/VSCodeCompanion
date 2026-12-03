using Avalonia.Controls;
using Avalonia.Interactivity;

namespace VSCodeCompanion.App.Views;

public partial class LogsWindow : Window
{
    public LogsWindow()
    {
        InitializeComponent();
        Title = AppVersion.WindowTitle(Title);
        Opened += async (_, _) => await RefreshAsync();
    }

    private async void RefreshClick(object? sender, RoutedEventArgs args) => await RefreshAsync();

    private async Task RefreshAsync()
    {
        try { LogText.Text = await Program.Log.ReadAsync(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            LogText.Text = $"Could not read local logs: {ex.Message}";
        }
    }
}
