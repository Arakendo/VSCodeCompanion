using VSCodeCompanion.Core;
using VSCodeCompanion.Infrastructure;
using Xunit;
namespace VSCodeCompanion.Tests;
public class GitFilesTests
{
    [Fact]
    public async Task BrowseHistoricalObjectsAndPatchWithoutChangingWorkingFiles()
    {
        using var temp = new TestDirectory();
        async Task Git(params string[] args)
        {
            var request = GitStatusReader.BuildRequest("git", temp.Root); request.ArgumentList.Clear();
            foreach (var arg in new[] { "-c", "user.name=Test", "-c", "user.email=test@example.invalid", "-c", "commit.gpgsign=false", "-c", "core.hooksPath=" + temp.Folder("hooks") }.Concat(args)) request.ArgumentList.Add(arg);
            var result = await BoundedProcessRunner.RunAsync(request, TimeSpan.FromSeconds(15), TestContext.Current.CancellationToken);
            Assert.True(result.ExitCode == 0, result.Error);
        }
        await Git("init", "-b", "main");
        var file = temp.File("folder/odd [name].txt", "original text");
        temp.File("binary.dat", "a\0b");
        temp.File("large.txt", new string('a', 128 * 1024 + 1));
        await Git("add", ".");
        var unborn = await new GitFilesReader().CompareAsync(temp.Root, GitDiffKind.Staged, "", "", TestContext.Current.CancellationToken);
        var unbornFile = await new GitFilesReader().ReadDiffAsync(unborn.Root, unborn.Files.Single(f => f.Path.Contains("odd")), TestContext.Current.CancellationToken);
        Assert.Equal("", unbornFile.Before); Assert.Equal("original text", unbornFile.After);
        await Git("commit", "-m", "initial");
        var repo = new GitRepositoryReader();
        var snapshot = await repo.ReadAsync(temp.Root, TestContext.Current.CancellationToken);
        var commit = Assert.Single(await repo.HistoryAsync(temp.Root, snapshot.Head!, 100, TestContext.Current.CancellationToken));
        await File.WriteAllTextAsync(file, "working copy changed", TestContext.Current.CancellationToken);
        var reader = new GitFilesReader();
        var root = await reader.TreeAsync(temp.Root, commit.Id, TestContext.Current.CancellationToken);
        var folder = root.Single(e => e.Name == "folder");
        Assert.True(folder.IsDirectory);
        var child = Assert.Single(await reader.TreeAsync(temp.Root, folder.ObjectId, TestContext.Current.CancellationToken));
        Assert.Equal("original text", await reader.PreviewAsync(temp.Root, child, TestContext.Current.CancellationToken));
        Assert.Contains("Binary", await reader.PreviewAsync(temp.Root, root.Single(e => e.Name == "binary.dat"), TestContext.Current.CancellationToken));
        Assert.Contains("128 KiB", await reader.PreviewAsync(temp.Root, root.Single(e => e.Name == "large.txt"), TestContext.Current.CancellationToken));
        Assert.Contains("+original text", await reader.PatchAsync(temp.Root, commit, TestContext.Current.CancellationToken));
        Assert.Equal("working copy changed", await File.ReadAllTextAsync(file, TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<ArgumentException>(() => reader.TreeAsync(temp.Root, "--help", TestContext.Current.CancellationToken));
        var initial = commit.Id;
        await Git("add", "folder/odd [name].txt");
        await File.WriteAllTextAsync(file, "unstaged third version", TestContext.Current.CancellationToken);
        var staged = await reader.CompareAsync(temp.Root, GitDiffKind.Staged, "", "", TestContext.Current.CancellationToken);
        Assert.Contains("+working copy changed", staged.Patch);
        Assert.DoesNotContain("unstaged third version", staged.Patch);
        var stagedFile = await reader.ReadDiffAsync(staged.Root, Assert.Single(staged.Files), TestContext.Current.CancellationToken);
        Assert.True(stagedFile.Available); Assert.Equal("original text", stagedFile.Before); Assert.Equal("working copy changed", stagedFile.After);
        var unstaged = await reader.CompareAsync(temp.Root, GitDiffKind.Unstaged, "", "", TestContext.Current.CancellationToken);
        Assert.Contains("+unstaged third version", unstaged.Patch);
        Assert.Contains("Current checkout: main", unstaged.Context);
        var workingFile = await reader.ReadDiffAsync(unstaged.Root, Assert.Single(unstaged.Files), TestContext.Current.CancellationToken);
        Assert.Equal("working copy changed", workingFile.Before); Assert.Equal("unstaged third version", workingFile.After);
        await Git("commit", "-m", "second");
        var compared = await reader.CompareAsync(temp.Root, GitDiffKind.Commits, initial, "main", TestContext.Current.CancellationToken);
        Assert.Contains("+working copy changed", compared.Patch);
        Assert.DoesNotContain("unstaged third version", compared.Patch);
        var committedFile = await reader.ReadDiffAsync(compared.Root, Assert.Single(compared.Files), TestContext.Current.CancellationToken);
        Assert.Equal("original text", committedFile.Before); Assert.Equal("working copy changed", committedFile.After);
        var rootDiff = await reader.CompareAsync(temp.Root, GitDiffKind.Commits, "(empty tree)", initial, TestContext.Current.CancellationToken);
        var added = await reader.ReadDiffAsync(rootDiff.Root, rootDiff.Files.Single(f => f.Path.Contains("odd")), TestContext.Current.CancellationToken);
        Assert.Equal("", added.Before); Assert.Equal("original text", added.After);
        Assert.False((await reader.ReadDiffAsync(rootDiff.Root, rootDiff.Files.Single(f => f.Path == "binary.dat"), TestContext.Current.CancellationToken)).Available);
        Assert.False((await reader.ReadDiffAsync(rootDiff.Root, rootDiff.Files.Single(f => f.Path == "large.txt"), TestContext.Current.CancellationToken)).Available);
        Assert.Equal("unstaged third version", await File.ReadAllTextAsync(file, TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<IOException>(() => reader.CompareAsync(temp.Root, GitDiffKind.Commits, "--help", "HEAD", TestContext.Current.CancellationToken));
        File.Delete(file); await Git("add", "--", "folder/odd [name].txt");
        var deletedReport = await reader.CompareAsync(temp.Root, GitDiffKind.Staged, "", "", TestContext.Current.CancellationToken);
        var deletedFile = await reader.ReadDiffAsync(deletedReport.Root, Assert.Single(deletedReport.Files), TestContext.Current.CancellationToken);
        Assert.Equal("working copy changed", deletedFile.Before); Assert.Equal("", deletedFile.After);

    }
}
