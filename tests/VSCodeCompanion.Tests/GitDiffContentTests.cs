using VSCodeCompanion.Core;
using VSCodeCompanion.Infrastructure;
using Xunit;
namespace VSCodeCompanion.Tests;
public class GitDiffContentTests
{
    [Fact]
    public void RawPathsPreserveWhitespaceAndHeaderLikeText()
    {
        var id = new string('a', 40); var zero = new string('0', 40);
        var file = Assert.Single(GitFilesReader.ParseChangedFiles($":100644 100644 {id} {zero} M\0odd\tname\n---.cs\0", true));
        Assert.Equal("odd\tname\n---.cs", file.Path); Assert.True(file.WorkingTree);
        Assert.Empty(GitFilesReader.ParseChangedFiles("", false));
        Assert.Throws<FormatException>(() => GitFilesReader.ParseChangedFiles("broken\0path\0", false));
    }

    [Fact]
    public async Task DeletedEmptyAndUnsafeFilesAreDistinct()
    {
        using var temp = new TestDirectory();
        var zero = new string('0', 40);
        var reader = new GitFilesReader(); var token = TestContext.Current.CancellationToken;
        var empty = new GitChangedFile("empty.txt", "A", zero, zero, "000000", "100644", true);
        temp.File("empty.txt", "");
        var result = await reader.ReadDiffAsync(temp.Root, empty, token);
        Assert.True(result.Available); Assert.Equal("", result.Before); Assert.Equal("", result.After);
        Assert.False((await reader.ReadDiffAsync(temp.Root, empty with { Path = "../outside.txt" }, token)).Available);
        Assert.False((await reader.ReadDiffAsync(temp.Root, empty with { Path = "empty.txt:stream" }, token)).Available);
        Assert.False((await reader.ReadDiffAsync(temp.Root, empty with { AfterMode = "120000" }, token)).Available);
        Assert.False((await reader.ReadDiffAsync(temp.Root, empty with { Status = "U" }, token)).Available);
        var deleted = await reader.ReadDiffAsync(temp.Root, empty with { Path = "missing.txt", Status = "D", AfterMode = "000000" }, token);
        Assert.True(deleted.Available); Assert.Equal("", deleted.After);
    }
}
