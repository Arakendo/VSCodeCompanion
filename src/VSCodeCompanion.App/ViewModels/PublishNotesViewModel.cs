using VSCodeCompanion.App.Localization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using VSCodeCompanion.Core;
namespace VSCodeCompanion.App.ViewModels;
public partial class PublishNotesViewModel(string repository, string branchRef, BranchNotes notes,
    INotesPublicationService service, Action<string> completed) : LocalizedViewModel
{
    public string Branch => branchRef;
    [ObservableProperty] private bool isBusy;
    [ObservableProperty] private string destination = "";
    [ObservableProperty] private string markdown = "";
    [ObservableProperty] private string previous = Loc.Get("Publish.NoCopy");
    [ObservableProperty] private string status = Loc.Get("Publish.Preparing");
    [ObservableProperty] private bool canPublish;
    private NotesPublicationPreview? preview;
    private CancellationTokenSource? cancellation;
    public void Cancel() => cancellation?.Cancel();
    [RelayCommand] public async Task PreviewAsync()
    {
        if (IsBusy) return;
        using var source = new CancellationTokenSource(); cancellation = source;
        IsBusy = true; CanPublish = false; preview = null;
        try
        {
            var result = await service.PreviewAsync(repository, branchRef, notes, source.Token);
            source.Token.ThrowIfCancellationRequested(); preview = result;
            Destination = result.Destination; Markdown = result.Markdown; Previous = result.PreviousText ?? Loc.Get("Publish.NoCopy");
            Status = Loc.Get(result.PreviousText is null ? "Publish.Private" : result.PreviousText == result.Markdown ? "Publish.Matches" : "Publish.Differs"); CanPublish = result.Markdown != result.PreviousText;
        }
        catch (Exception ex) when (Expected(ex)) { Status = ex.Message; }
        finally { IsBusy = false; cancellation = null; }
    }
    [RelayCommand] private async Task PublishAsync()
    {
        if (IsBusy || !CanPublish || preview is null) return;
        using var source = new CancellationTokenSource(); cancellation = source;
        IsBusy = true; CanPublish = false;
        try
        {
            await service.PublishAsync(preview, source.Token);
            Status = Loc.Get("Publish.Success");
            completed(Status);
            Previous = Markdown;
        }
        catch (Exception ex) when (Expected(ex)) { preview = null; Status = ex.Message; }
        finally { IsBusy = false; cancellation = null; }
    }
    private static bool Expected(Exception ex) => ex is IOException or UnauthorizedAccessException or ArgumentException or FormatException
        or System.Text.Json.JsonException or OperationCanceledException or TimeoutException or System.ComponentModel.Win32Exception;
}
