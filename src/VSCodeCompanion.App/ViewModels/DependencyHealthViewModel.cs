using VSCodeCompanion.App.Localization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using VSCodeCompanion.Core;

namespace VSCodeCompanion.App.ViewModels;

public partial class DependencyHealthViewModel(ProjectEntry project, IDependencyHealthReader reader,
    DependencyReport? cached, Func<DependencyReport, Task> completed) : LocalizedViewModel
{
    public string ProjectName => project.Name;
    private CancellationTokenSource? cancellation;
    [ObservableProperty] private bool isChecking;
    [ObservableProperty] private bool lastCheckFailed;
    [ObservableProperty] private string status = cached is null ? Loc.Get("Main.NotChecked") : DependencyLabels.Summary(cached);
    [ObservableProperty] private DependencyReport? report = cached;
    public string Freshness => Report is null ? "" : Loc.Format("Dependency.Freshness", Report.CheckedUtc.LocalDateTime);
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
        Status = Loc.Get("Dependency.Checking");
        try
        {
            var result = await Task.Run(() => reader.CheckAsync(project, source.Token), source.Token);
            source.Token.ThrowIfCancellationRequested();
            Report = result;
            await completed(result);
            Status = DependencyLabels.Summary(result) + (result.Packages.Length == 0 ? " · " + Loc.Get("Dependency.Empty") : "");
        }
        catch (OperationCanceledException) { LastCheckFailed = true; Status = source.IsCancellationRequested ? Loc.Get("Dependency.Cancelled") : Loc.Get("Dependency.Timeout"); }
        catch (Exception ex) when (ex is IOException or HttpRequestException or System.Text.Json.JsonException or InvalidOperationException or FormatException or KeyNotFoundException or ArgumentException)
        { LastCheckFailed = true; Status = Loc.Format("Dependency.Failed", ex.Message); }
        finally { cancellation = null; IsChecking = false; }
    }
    [RelayCommand] public void Cancel() => cancellation?.Cancel();
}
