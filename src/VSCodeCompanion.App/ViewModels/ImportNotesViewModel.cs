using VSCodeCompanion.App.Localization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using VSCodeCompanion.Core;
namespace VSCodeCompanion.App.ViewModels;

public partial class ImportNotesViewModel(string repository, string branch, BranchNotes local,
    INotesImportService service, Func<BranchNotes, Task<string>> apply) : LocalizedViewModel
{
    public string Branch => branch;
    [ObservableProperty] private bool isBusy;
    [ObservableProperty] private bool canImport;
    [ObservableProperty] private bool finished;
    public bool CanRefresh => !IsBusy && !Finished;
    partial void OnIsBusyChanged(bool value) => OnPropertyChanged(nameof(CanRefresh));
    partial void OnFinishedChanged(bool value) => OnPropertyChanged(nameof(CanRefresh));
    [ObservableProperty] private string destination = "";
    [ObservableProperty] private string status = Loc.Get("Import.Preparing");
    [ObservableProperty] private string recoveryPath = "";
    [ObservableProperty] private GitFileDiff? diff;
    private NotesImportPreview? preview;
    private CancellationTokenSource? cancellation;
    public void Cancel() => cancellation?.Cancel();
    [RelayCommand] public async Task PreviewAsync()
    {
        if (IsBusy || Finished) return;
        using var source = new CancellationTokenSource(); cancellation = source;
        IsBusy = true; CanImport = false; preview = null; Diff = null;
        try
        {
            var result = await service.PreviewImportAsync(repository, branch, source.Token);
            source.Token.ThrowIfCancellationRequested(); preview = result; Destination = result.Source.Destination;
            var before = NotesMarkdownCodec.Encode(branch, local);
            var after = NotesMarkdownCodec.Encode(branch, result.Notes);
            Diff = new("branch-notes.md", before, after, Loc.Get("Import.Direction"));
            CanImport = before != after;
            Status = CanImport ? Loc.Format("Import.Ready", result.Notes.Tasks.Length)
                : Loc.Get("Import.Matches");
        }
        catch (Exception ex) when (Expected(ex)) { Status = ex.Message; }
        finally { IsBusy = false; cancellation = null; }
    }
    [RelayCommand] private async Task ImportAsync()
    {
        if (IsBusy || !CanImport || preview is null) return;
        using var source = new CancellationTokenSource(); cancellation = source; IsBusy = true; CanImport = false;
        try
        {
            var notes = await service.ValidateImportAsync(preview, source.Token);
            source.Token.ThrowIfCancellationRequested();
            RecoveryPath = await apply(notes);
            Finished = true;
            Status = Loc.Get("Import.Success");
            preview = null;
        }
        catch (Exception ex) when (Expected(ex)) { preview = null; Status = ex.Message; }
        finally { IsBusy = false; cancellation = null; }
    }
    private static bool Expected(Exception ex) => ex is IOException or UnauthorizedAccessException or ArgumentException or FormatException
        or System.Text.Json.JsonException or OperationCanceledException or TimeoutException or System.ComponentModel.Win32Exception;
}
