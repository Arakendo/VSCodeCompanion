using VSCodeCompanion.App.Localization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using VSCodeCompanion.Core;
using System.Collections.ObjectModel;
namespace VSCodeCompanion.App.ViewModels;
public partial class GitCompareViewModel(string repository, IGitComparisonReader reader, bool workingOnly = false) : LocalizedViewModel
{
    public string Repository => repository;
    public string[] Modes { get; } = workingOnly ? ["Staged changes", "Unstaged changes"] : ["Commits / branches", "Staged changes", "Unstaged changes"];
    [ObservableProperty] private string mode = workingOnly ? "Unstaged changes" : "Commits / branches";
    [ObservableProperty] private string from = "HEAD";
    [ObservableProperty] private string to = "HEAD";
    [ObservableProperty] private bool isBusy;
    [ObservableProperty] private string status = Loc.Get("Compare.Help");
    [ObservableProperty] private string context = "";
    [ObservableProperty] private string patch = "";
    public ObservableCollection<GitChangedFile> Files { get; } = [];
    [ObservableProperty] private GitChangedFile? selectedFile;
    [ObservableProperty] private GitFileDiff? fileDiff;
    [ObservableProperty] private bool showPatch;
    [ObservableProperty] private string fileStatus = "";
    public GitFileDiff? CurrentDiff => ShowPatch ? null : FileDiff;
    partial void OnFileDiffChanged(GitFileDiff? value) => OnPropertyChanged(nameof(CurrentDiff));
    partial void OnShowPatchChanged(bool value) => OnPropertyChanged(nameof(CurrentDiff));
    private CancellationTokenSource? fileCancellation;
    private string root = "";
    partial void OnSelectedFileChanged(GitChangedFile? value) => _ = LoadFileAsync(value);
    private async Task LoadFileAsync(GitChangedFile? file)
    {
        fileCancellation?.Cancel(); FileDiff = null; FileStatus = "";
        if (file is null || reader is not IGitDiffContentReader content) return;
        using var source = new CancellationTokenSource(); fileCancellation = source;
        FileStatus = Loc.Get("Compare.Loading");
        try
        {
            var result = await content.ReadDiffAsync(root, file, source.Token);
            if (source.IsCancellationRequested) return;
            FileDiff = result; FileStatus = result.Description;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or FormatException or TimeoutException or OperationCanceledException or System.ComponentModel.Win32Exception)
        { if (!source.IsCancellationRequested) { FileStatus = ex.Message; FileDiff = new(file.Path, null, null, ex.Message); } }
        finally { if (fileCancellation == source) fileCancellation = null; }
    }
    private CancellationTokenSource? cancellation;
    public bool UsesRevisions => Mode == "Commits / branches";
    partial void OnModeChanged(string value) { OnPropertyChanged(nameof(UsesRevisions)); Context = ""; Patch = ""; ClearFiles(); }
    private void ClearFiles() { fileCancellation?.Cancel(); SelectedFile = null; Files.Clear(); FileDiff = null; FileStatus = ""; }
    [RelayCommand] private void Cancel() => cancellation?.Cancel();
    public void Close() { cancellation?.Cancel(); fileCancellation?.Cancel(); }
    [RelayCommand] private async Task CompareAsync()
    {
        if (IsBusy) return;
        using var source = new CancellationTokenSource(); cancellation = source; IsBusy = true;
        ClearFiles(); Patch = ""; Context = ""; Status = Loc.Get("Compare.Reading");
        try
        {
            var kind = Mode == "Commits / branches" ? GitDiffKind.Commits : Mode == "Staged changes" ? GitDiffKind.Staged : GitDiffKind.Unstaged;
            var result = await reader.CompareAsync(repository, kind, From, To, source.Token);
            source.Token.ThrowIfCancellationRequested(); Context = result.Context; Patch = result.Patch;
            root = result.Root;
            foreach (var file in result.Files) Files.Add(file);
            SelectedFile = Files.FirstOrDefault();
            Status = Loc.Format("Compare.Checked", DateTimeOffset.Now);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or FormatException or TimeoutException or OperationCanceledException or System.ComponentModel.Win32Exception)
        { Status = ex is OperationCanceledException ? Loc.Get("Compare.Cancelled") : ex.Message; }
        finally { cancellation = null; IsBusy = false; }
    }
}
