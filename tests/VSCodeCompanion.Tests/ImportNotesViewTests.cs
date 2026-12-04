using Avalonia.Headless.XUnit;
using VSCodeCompanion.App.ViewModels;
using VSCodeCompanion.App.Views;
using VSCodeCompanion.Core;
using Xunit;
namespace VSCodeCompanion.Tests;
public class ImportNotesViewTests
{
    [AvaloniaFact]
    public async Task PreviewDoesNotApplyAndFailureRequiresNewReview()
    {
        var service = new FakeImport(); var writes = 0;
        var vm = new ImportNotesViewModel("repo", "refs/heads/main", new("private", []), service,
            _ => { writes++; return Task.FromResult("recovery.json"); });
        var window = new ImportNotesWindow(vm); window.Show();
        try
        {
            await vm.PreviewAsync(); Assert.Equal(0, writes); Assert.True(vm.CanImport);
            Assert.Contains("private", vm.Diff!.Before); Assert.Contains("repository", vm.Diff.After);
            service.Fail = true; await vm.ImportCommand.ExecuteAsync(null);
            Assert.Equal(0, writes); Assert.False(vm.CanImport);
            service.Fail = false; await vm.PreviewAsync(); await vm.ImportCommand.ExecuteAsync(null);
            Assert.Equal(1, writes); Assert.True(vm.Finished); Assert.False(vm.CanRefresh);
            await vm.ImportCommand.ExecuteAsync(null); Assert.Equal(1, writes);
        }
        finally { window.Close(); }
    }
    private sealed class FakeImport : INotesImportService
    {
        public bool Fail;
        public Task<NotesImportPreview> PreviewImportAsync(string repository, string branchRef, CancellationToken token)
            => Task.FromResult(new NotesImportPreview(new(repository, branchRef, "head", "file.md", "", "", "hash"), new("repository", [])));
        public Task<BranchNotes> ValidateImportAsync(NotesImportPreview preview, CancellationToken token)
        { if (Fail) throw new IOException("Source changed"); return Task.FromResult(preview.Notes); }
    }
}
