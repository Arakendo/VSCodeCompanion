using Avalonia.Headless.XUnit;
using VSCodeCompanion.App.ViewModels;
using VSCodeCompanion.App.Views;
using VSCodeCompanion.Core;
using Xunit;
namespace VSCodeCompanion.Tests;
public class GitCompareTests
{
    [AvaloniaFact]
    public async Task LateFileReadsCannotReplaceNewSelectionOrClearedMode()
    {
        var reader = new DeferredReader(); var vm = new GitCompareViewModel("test", reader);
        await vm.CompareCommand.ExecuteAsync(null);
        var first = vm.Files[0]; var second = vm.Files[1];
        vm.SelectedFile = second;
        reader.Pending[first.Path].SetResult(new(first.Path, "old", "stale", "old result"));
        reader.Pending[second.Path].SetResult(new(second.Path, "before", "after", "current result"));
        await Avalonia.Threading.Dispatcher.UIThread.InvokeAsync(() => { }, Avalonia.Threading.DispatcherPriority.Background);
        Assert.Equal(second.Path, vm.CurrentDiff?.Name);
        vm.ShowPatch = true; Assert.Null(vm.CurrentDiff);
        vm.ShowPatch = false; Assert.NotNull(vm.CurrentDiff);
        vm.Mode = "Staged changes"; Assert.Null(vm.CurrentDiff); Assert.Empty(vm.Files);
        vm.Close();
    }
    private sealed class DeferredReader : IGitComparisonReader, IGitDiffContentReader
    {
        public Dictionary<string, TaskCompletionSource<GitFileDiff>> Pending { get; } = [];
        public Task<GitDiffReport> CompareAsync(string repository, GitDiffKind kind, string from, string to, CancellationToken token)
            => Task.FromResult(new GitDiffReport("context", "patch") { Root = repository, Files = [new("one", "M", "", "", "", "", false), new("two", "M", "", "", "", "", false)] });
        public Task<GitFileDiff> ReadDiffAsync(string root, GitChangedFile file, CancellationToken token)
        { var source = new TaskCompletionSource<GitFileDiff>(); Pending[file.Path] = source; return source.Task; }
    }
    [AvaloniaFact]
    public async Task ModeChangesClearOldPatchAndFailuresCannotLookLikeSuccess()
    {
        var reader = new FakeReader();
        var vm = new GitCompareViewModel("test", reader);
        var window = new GitCompareWindow(vm); window.Show();
        try
        {
            await vm.CompareCommand.ExecuteAsync(null);
            Assert.Equal("patch", vm.Patch);
            vm.Mode = vm.Modes[1]; Assert.Empty(vm.Patch); Assert.False(vm.UsesRevisions);
            await vm.CompareCommand.ExecuteAsync(null);
            Assert.Equal(GitDiffKind.Staged, reader.Kind);
            reader.Fail = true;
            await vm.CompareCommand.ExecuteAsync(null);
            Assert.Empty(vm.Patch); Assert.Empty(vm.Context); Assert.Contains("failed", vm.Status);
        }
        finally { window.Close(); }
    }
    private sealed class FakeReader : IGitComparisonReader
    {
        public bool Fail;
        public GitDiffKind Kind;
        public Task<GitDiffReport> CompareAsync(string repository, GitDiffKind kind, string from, string to, CancellationToken token)
        { Kind = kind; if (Fail) throw new IOException("Read failed"); return Task.FromResult(new GitDiffReport("context", "patch")); }
    }
}
