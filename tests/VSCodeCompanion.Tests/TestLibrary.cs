using VSCodeCompanion.Core;

namespace VSCodeCompanion.Tests;

internal sealed class MemoryStore : ILibraryStore
{
    public LibraryState State { get; set; } = new();
    public DiscoveredProject[] Cache { get; set; } = [];
    public bool FailWrites { get; set; }
    public Task<LibraryLoad> LoadAsync() => Task.FromResult(new LibraryLoad(State, Cache));
    public Task SaveAsync(LibraryState state)
    {
        if (FailWrites) throw new IOException("Metadata storage unavailable.");
        State = state;
        return Task.CompletedTask;
    }
    public Task SaveCacheAsync(DiscoveredProject[] cache) { Cache = cache; return Task.CompletedTask; }
    public Task RecoverBackupAsync() => Task.CompletedTask;

    public static MemoryStore Samples()
    {
        var entries = new SampleProjects().Entries;
        return new()
        {
            State = new() { Projects = entries.Select(p => new ProjectMetadata(p.Id, p.DirectoryPath, p.Name, p.IsFavorite)).ToArray() },
            Cache = entries.Select(p => new DiscoveredProject(p.DirectoryPath, p.Technologies.ToArray(), p.Components.ToArray(), true)).ToArray()
        };
    }
}

internal sealed class FixedDiscovery(ScanResult result) : IProjectDiscovery
{
    public Task<ScanResult> ScanAsync(LibraryState state, IProgress<ScanProgress>? progress, CancellationToken token) => Task.FromResult(result);
    public Task<DiscoveredProject> InspectAsync(string path, CancellationToken token) =>
        Task.FromResult(new DiscoveredProject(path, [], [], false));
}

internal sealed class FakeLauncher : IProjectLauncher
{
    public bool Fail { get; set; }
    public int Calls { get; private set; }
    public Task<string> LaunchAsync(string path, LaunchTarget target, LaunchPreferences preferences)
    {
        Calls++;
        if (Fail) throw new IOException("Tool could not start.");
        return Task.FromResult("Test editor");
    }
}

internal sealed class FakeGitReader : IGitStatusReader
{
    public Task<GitStatus> ReadAsync(string path, CancellationToken token) => Task.FromResult(new GitStatus(GitAvailability.NotRepository));
}

internal sealed class TestDirectory : IDisposable
{
    public string Root { get; } = Path.Combine(Path.GetTempPath(), "VSCodeCompanion-tests", Guid.NewGuid().ToString("N"));
    public TestDirectory() => Directory.CreateDirectory(Root);
    public string Folder(string relative)
    {
        var path = Path.GetFullPath(Path.Combine(Root, relative));
        Directory.CreateDirectory(path);
        return path;
    }
    public string File(string relative, string contents = "")
    {
        var path = Path.GetFullPath(Path.Combine(Root, relative));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        System.IO.File.WriteAllText(path, contents);
        return path;
    }
    public void Dispose()
    {
        // Git object files are read-only on Windows; this directory contains only this test's fixtures.
        foreach (var file in Directory.EnumerateFiles(Root, "*", SearchOption.AllDirectories))
            System.IO.File.SetAttributes(file, FileAttributes.Normal);
        Directory.Delete(Root, true);
    }
}

