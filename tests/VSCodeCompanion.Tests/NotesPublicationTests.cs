using System.Text.Json;
using VSCodeCompanion.Core;
using VSCodeCompanion.Infrastructure;
using Xunit;
namespace VSCodeCompanion.Tests;
public class NotesPublicationTests
{
    [Fact]
    public async Task ImportReadsWithoutWritingAndRejectsChangedSourceOrCheckout()
    {
        using var temp = new TestDirectory(); var token = TestContext.Current.CancellationToken;
        await Git(temp.Root, "init", "-b", "main"); await Git(temp.Root, "commit", "--allow-empty", "-m", "initial");
        var service = new NotesPublicationService();
        await Assert.ThrowsAsync<IOException>(() => service.PreviewImportAsync(temp.Root, "refs/heads/main", token));
        var notes = new BranchNotes("Published plan", [new(Guid.NewGuid(), "Review", true)]);
        var path = temp.File(".companion/branches/" + NotesPublicationService.FileName("refs/heads/main"), NotesMarkdownCodec.Encode("refs/heads/main", notes));
        var bytes = await File.ReadAllBytesAsync(path, token);
        var preview = await service.PreviewImportAsync(temp.Root, "refs/heads/main", token);
        var imported = await service.ValidateImportAsync(preview, token);
        Assert.Equal(notes.Tasks, imported.Tasks); Assert.Equal(notes.Scratchpad, imported.Scratchpad);
        Assert.Equal(bytes, await File.ReadAllBytesAsync(path, token)); Assert.Empty(await Git(temp.Root, "diff", "--cached", "--name-only"));
        await File.WriteAllTextAsync(path, NotesMarkdownCodec.Encode("refs/heads/main", notes with { Scratchpad = "changed" }), token);
        await Assert.ThrowsAsync<IOException>(() => service.ValidateImportAsync(preview, token));
        preview = await service.PreviewImportAsync(temp.Root, "refs/heads/main", token);
        await Git(temp.Root, "checkout", "-b", "other");
        await Assert.ThrowsAsync<IOException>(() => service.ValidateImportAsync(preview, token));
    }

    [Fact]
    public async Task ImportRetainsRecoveryBeyondAutosavesAndRejectsStaleLocalNotes()
    {
        using var temp = new TestDirectory(); var store = new BranchNotesStore(temp.Root); var project = Guid.NewGuid();
        var original = new BranchNotes("Private notes", [new(Guid.NewGuid(), "Keep identity", false)]);
        var imported = original with { Scratchpad = "Repository notes" };
        await store.SaveAsync(project, "refs/heads/main", original);
        var recovery = await store.ImportAsync(project, "refs/heads/main", original, imported);
        Assert.Equal(imported.Scratchpad, (await store.LoadAsync(project, "refs/heads/main")).Scratchpad);
        await store.SaveAsync(project, "refs/heads/main", imported with { Scratchpad = "Later edit" });
        var restored = JsonSerializer.Deserialize<BranchNotes>(await File.ReadAllTextAsync(recovery, TestContext.Current.CancellationToken))!;
        Assert.Equal(original.Scratchpad, restored.Scratchpad); Assert.Equal(original.Tasks, restored.Tasks);
        await Assert.ThrowsAsync<IOException>(() => store.ImportAsync(project, "refs/heads/main", imported, original));
        Assert.Equal("Later edit", (await store.LoadAsync(project, "refs/heads/main")).Scratchpad);
        Assert.Empty(Directory.GetFiles(temp.Root, "*.tmp", SearchOption.AllDirectories));
    }
    [Theory]
    [InlineData("")]
    [InlineData("Unicode café\n\n## Tasks\n\nThis heading belongs to my notes.\n")]
    public void MarkdownRoundTripsTextAndTaskIdentities(string scratchpad)
    {
        var original = new BranchNotes(scratchpad, [new(Guid.NewGuid(), "One\nSecond line\n", true), new(Guid.NewGuid(), "Unchecked **Markdown**", false)]);
        var markdown = NotesMarkdownCodec.Encode("refs/heads/feature/one", original);
        var restored = NotesMarkdownCodec.Decode(markdown);
        Assert.Equal("refs/heads/feature/one", restored.BranchRef);
        Assert.Equal(original.Scratchpad, restored.Notes.Scratchpad);
        Assert.Equal(original.Tasks, restored.Notes.Tasks);
    }
    [Fact]
    public void NamesAreSafeAndCaseDistinct()
    {
        var a = NotesPublicationService.FileName("refs/heads/feature/One");
        var b = NotesPublicationService.FileName("refs/heads/feature/one");
        Assert.NotEqual(a, b);
        Assert.DoesNotContain('/', a); Assert.DoesNotContain('\\', a);
        Assert.Throws<FormatException>(() => NotesMarkdownCodec.Decode("Unrelated Markdown"));
    }
    [Fact]
    public async Task PublishWritesOnlyReviewedNotesAndRejectsExternalChanges()
    {
        using var temp = new TestDirectory();
        await Git(temp.Root, "init", "-b", "main");
        await Git(temp.Root, "commit", "--allow-empty", "-m", "initial");
        var service = new NotesPublicationService();
        var notes = new BranchNotes("Private plan", [new(Guid.NewGuid(), "Review", false)]);
        var preview = await service.PreviewAsync(temp.Root, "refs/heads/main", notes, TestContext.Current.CancellationToken);
        Assert.False(File.Exists(preview.Destination)); // Preview does not create files.
        await service.PublishAsync(preview, TestContext.Current.CancellationToken);
        Assert.Equal(preview.Markdown, await File.ReadAllTextAsync(preview.Destination, TestContext.Current.CancellationToken));
        Assert.Empty(await Git(temp.Root, "diff", "--cached", "--name-only"));
        var next = await service.PreviewAsync(temp.Root, "refs/heads/main", notes with { Scratchpad = "Updated" }, TestContext.Current.CancellationToken);
        await File.AppendAllTextAsync(next.Destination, "External edits", TestContext.Current.CancellationToken);
        await Assert.ThrowsAsync<IOException>(() => service.PublishAsync(next, TestContext.Current.CancellationToken));
        Assert.EndsWith("External edits", await File.ReadAllTextAsync(next.Destination, TestContext.Current.CancellationToken));
        Assert.Empty(Directory.GetFiles(Path.GetDirectoryName(next.Destination)!, "*.tmp"));
    }
    [Fact]
    public async Task BranchAndHeadChangesInvalidatePreview()
    {
        using var temp = new TestDirectory();
        await Git(temp.Root, "init", "-b", "main");
        var service = new NotesPublicationService();
        var preview = await service.PreviewAsync(temp.Root, "refs/heads/main", new("", []), TestContext.Current.CancellationToken);
        await Git(temp.Root, "commit", "--allow-empty", "-m", "first");
        await Assert.ThrowsAsync<IOException>(() => service.PublishAsync(preview, TestContext.Current.CancellationToken));
        preview = await service.PreviewAsync(temp.Root, "refs/heads/main", new("", []), TestContext.Current.CancellationToken);
        await Git(temp.Root, "checkout", "-b", "other");
        await Assert.ThrowsAsync<IOException>(() => service.PublishAsync(preview, TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<IOException>(() => service.PreviewAsync(temp.Root, "refs/heads/main", new("", []), TestContext.Current.CancellationToken));
        Assert.False(File.Exists(preview.Destination));
    }
    [Fact]
    public async Task UnrelatedDestinationIsPreserved()
    {
        using var temp = new TestDirectory();
        await Git(temp.Root, "init", "-b", "main");
        var destination = temp.File(".companion/branches/" + NotesPublicationService.FileName("refs/heads/main"), "Do not overwrite");
        await Assert.ThrowsAsync<FormatException>(() => new NotesPublicationService().PreviewAsync(temp.Root, "refs/heads/main", new("", []), TestContext.Current.CancellationToken));
        Assert.Equal("Do not overwrite", await File.ReadAllTextAsync(destination, TestContext.Current.CancellationToken));
    }
    [Fact]
    public async Task JunctionCannotRedirectPublicationOutsideCompanionDirectory()
    {
        if (!OperatingSystem.IsWindows()) return;
        using var temp = new TestDirectory();
        await Git(temp.Root, "init", "-b", "main");
        var outside = temp.Folder("outside");
        var link = Path.Combine(temp.Root, ".companion");
        var request = new System.Diagnostics.ProcessStartInfo("cmd.exe");
        foreach (var arg in new[] { "/c", "mklink", "/J", link, outside }) request.ArgumentList.Add(arg);
        var result = await BoundedProcessRunner.RunAsync(request, TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        Assert.True(result.ExitCode == 0, result.Error);
        try
        {
            await Assert.ThrowsAsync<IOException>(() => new NotesPublicationService().PreviewAsync(temp.Root, "refs/heads/main", new("", []), TestContext.Current.CancellationToken));
            Assert.Empty(Directory.GetFileSystemEntries(outside));
        }
        finally { Directory.Delete(link); }
    }
    private static async Task<string> Git(string path, params string[] args)
    {
        var request = GitStatusReader.BuildRequest("git", path); request.ArgumentList.Clear();
        foreach (var arg in new[] { "-c", "user.name=Test", "-c", "user.email=test@example.invalid", "-c", "commit.gpgsign=false", "-c", "core.hooksPath=" + Path.Combine(path, "empty-hooks") }.Concat(args)) request.ArgumentList.Add(arg);
        request.Environment["GIT_CONFIG_NOSYSTEM"] = "1"; request.Environment["GIT_CONFIG_GLOBAL"] = "NUL";
        var result = await BoundedProcessRunner.RunAsync(request, TimeSpan.FromSeconds(15), TestContext.Current.CancellationToken);
        Assert.True(result.ExitCode == 0, result.Error); return result.Output.Trim();
    }
}
