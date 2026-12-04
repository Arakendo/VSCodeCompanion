using Avalonia.Headless.XUnit;
using VSCodeCompanion.App.ViewModels;
using VSCodeCompanion.App.Views;
using VSCodeCompanion.Core;
using Xunit;
namespace VSCodeCompanion.Tests;
public class PublishNotesViewTests
{
    [AvaloniaFact]
    public async Task ArabicPublicationKeepsMarkdownInvariantAndLabelsTheReview()
    {
        var previous = System.Globalization.CultureInfo.CurrentUICulture;
        PublishNotesWindow? window = null;
        try
        {
            var notes = new BranchNotes("Private / ملاحظات", [new(Guid.NewGuid(), "Review", false)]);
            var expected = NotesMarkdownCodec.Encode("refs/heads/main", notes);
            System.Globalization.CultureInfo.CurrentUICulture = System.Globalization.CultureInfo.GetCultureInfo("ar");
            var service = new FakePublication();
            var vm = new PublishNotesViewModel("repo", "refs/heads/main", notes, service, _ => { });
            window = new PublishNotesWindow(vm); window.Show();
            await vm.PreviewAsync();
            Assert.Equal(expected, vm.Markdown);
            Assert.Equal("refs/heads/main", vm.Branch);
            Assert.Equal("خاصة · لا توجد نسخة في المستودع", vm.Status);
            Assert.Equal(0, service.Writes);
            Assert.Equal(Avalonia.Media.FlowDirection.LeftToRight, window.FlowDirection);
            var converter = new VSCodeCompanion.App.Localization.OptionConverter();
            Assert.Equal("التغييرات المجهزة", converter.Convert("Staged changes", typeof(string), null, System.Globalization.CultureInfo.CurrentCulture));
            await vm.PublishCommand.ExecuteAsync(null);
            Assert.Equal(1, service.Writes);
            Assert.Equal(expected, vm.Previous);
        }
        finally { window?.Close(); System.Globalization.CultureInfo.CurrentUICulture = previous; }
    }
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
