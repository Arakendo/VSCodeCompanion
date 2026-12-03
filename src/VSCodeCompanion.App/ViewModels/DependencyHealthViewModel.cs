using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using VSCodeCompanion.Core;

namespace VSCodeCompanion.App.ViewModels;

public partial class DependencyHealthViewModel(ProjectEntry project, IDependencyHealthReader reader,
    DependencyReport? cached, Func<DependencyReport, Task> completed) : ObservableObject
{
    public string ProjectName => project.Name;
    private CancellationTokenSource? cancellation;
    [ObservableProperty] private bool isChecking;
    [ObservableProperty] private bool lastCheckFailed;
    [ObservableProperty] private string status = cached is null ? "Not checked" : cached.Summary;
    [ObservableProperty] private DependencyReport? report = cached;
    public string Freshness => Report is null ? "" : $"Checked {Report.CheckedUtc.LocalDateTime:g} · feed cache up to 30 minutes";
    public string Warnings => string.Join(Environment.NewLine, Report?.Warnings ?? []);
    public DependencyFinding[] Packages => Report?.Packages ?? [];
    partial void OnReportChanged(DependencyReport? value)
    {
        OnPropertyChanged(nameof(Freshness)); OnPropertyChanged(nameof(Warnings)); OnPropertyChanged(nameof(Packages));
    }
    [RelayCommand]
    private async Task CheckAsync()
    {
        if (IsChecking) return;
        using var source = new CancellationTokenSource();
        cancellation = source;
        IsChecking = true;
        LastCheckFailed = false;
        Status = "Checking resolved packages against NuGet.org...";
        try
        {
            var result = await Task.Run(() => reader.CheckAsync(project, source.Token), source.Token);
            source.Token.ThrowIfCancellationRequested();
            Report = result;
            await completed(result);
            Status = result.Summary + (result.Packages.Length == 0 ? " · No resolved packages found" : "");
        }
        catch (OperationCanceledException) { LastCheckFailed = true; Status = source.IsCancellationRequested ? "Check cancelled · previous results retained" : "Check timed out · previous results retained"; }
        catch (Exception ex) when (ex is IOException or HttpRequestException or System.Text.Json.JsonException or InvalidOperationException or FormatException or KeyNotFoundException or ArgumentException)
        { LastCheckFailed = true; Status = $"Check unavailable: {ex.Message}. Previous results retained."; }
        finally { cancellation = null; IsChecking = false; }
    }
    [RelayCommand] public void Cancel() => cancellation?.Cancel();
}
