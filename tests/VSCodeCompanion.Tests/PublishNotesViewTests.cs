using Avalonia.Headless.XUnit;
using VSCodeCompanion.App.ViewModels;
using VSCodeCompanion.App.Views;
using VSCodeCompanion.Core;
using Xunit;
namespace VSCodeCompanion.Tests;
public class PublishNotesViewTests
{
    [AvaloniaFact]
    public async Task PreviewDoesNotPublishAndFailedWriteRequiresNewPreview()
    {
        var service = new FakePublication();
        var vm = new PublishNotesViewModel("repo", "refs/heads/main", new("plan", []), service, _ => { });
        var window = new PublishNotesWindow(vm); window.Show();
        try
        {
            await vm.PreviewAsync(); Assert.Equal(0, service.Writes); Assert.True(vm.CanPublish);
            service.Fail = true;
            await vm.PublishCommand.ExecuteAsync(null);
            Assert.False(vm.CanPublish); Assert.Contains("changed", vm.Status);
            service.Fail = false; await vm.PreviewAsync();
            await vm.PublishCommand.ExecuteAsync(null);
            Assert.Contains("not staged or committed", vm.Status); Assert.False(vm.CanPublish);
        }
        finally { window.Close(); }
    }
    private sealed class FakePublication : INotesPublicationService
    {
        public bool Fail; public int Writes;
        public Task<NotesPublicationPreview> PreviewAsync(string repository, string branchRef, BranchNotes notes, CancellationToken token)
            => Task.FromResult(new NotesPublicationPreview(repository, branchRef, "head", "destination", NotesMarkdownCodec.Encode(branchRef, notes), null, null));
        public Task PublishAsync(NotesPublicationPreview preview, CancellationToken token)
        { Writes++; if (Fail) throw new IOException("Repository changed"); return Task.CompletedTask; }
    }
}
