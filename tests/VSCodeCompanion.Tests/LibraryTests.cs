using System.Text.Json;
using VSCodeCompanion.Core;
using VSCodeCompanion.Infrastructure;
using Xunit;

namespace VSCodeCompanion.Tests;

public class LibraryTests
{
    [Fact]
    public async Task DiscoveryDeduplicatesRootsAndStopsAtRepositoryBoundaries()
    {
        using var temp = new TestDirectory();
        var repo = temp.Folder("group/repo");
        temp.File("group/repo/.git", "gitdir: elsewhere");
        temp.File("group/repo/Cargo.toml");
        temp.File("group/repo/src/app/app.csproj");
        temp.File("group/repo/nested/.git");
        temp.File("group/repo/nested/package.json");
        temp.File("group/repo/node_modules/ignored/package.json");
        var result = await new ProjectDiscoveryService().ScanAsync(new()
        {
            SourceRoots = [temp.Root, repo, repo.ToUpperInvariant()]
        }, null, TestContext.Current.CancellationToken);
        var project = Assert.Single(result.Projects);
        Assert.Equal(repo, project.Path);
        Assert.True(project.HasGit);
        Assert.Contains("Rust", project.Technologies);
        Assert.Contains(".NET", project.Technologies);
        Assert.DoesNotContain("Node", project.Technologies);
        Assert.Equal(2, project.Components.Length);
    }

    [Fact]
    public async Task DepthExclusionsAndManualRegistrationHaveDistinctSemantics()
    {
        using var temp = new TestDirectory();
        var excluded = temp.Folder("excluded");
        var manual = temp.Folder("excluded/manual");
        temp.File("excluded/manual/package.json");
        temp.File("one/two/three/four/Cargo.toml");
        var result = await new ProjectDiscoveryService().ScanAsync(new()
        {
            SourceRoots = [temp.Root], Exclusions = [excluded], DiscoveryDepth = 3,
            Projects = [new(Guid.NewGuid(), manual, IsManual: true)]
        }, null, TestContext.Current.CancellationToken);
        Assert.Equal(manual, Assert.Single(result.Projects).Path);
    }

    [Fact]
    public async Task CancelledScanRetainsMetadataAndPreviousCache()
    {
        var store = MemoryStore.Samples();
        var id = store.State.Projects[0].Id;
        var service = new ProjectLibraryService(store, new FixedDiscovery(new([], [], true)));
        await service.InitializeAsync();
        var result = await service.RefreshAsync(null, new CancellationToken(true));
        Assert.True(result.Cancelled);
        Assert.Equal(3, service.State.Projects.Length);
        Assert.Contains(service.State.Projects, p => p.Id == id);
        Assert.Equal(3, service.Cache.Length);
    }

    [Fact]
    public async Task AlreadyCancelledRealScannerStopsWithoutResults()
    {
        using var temp = new TestDirectory();
        temp.File("repo/Cargo.toml");
        var result = await new ProjectDiscoveryService().ScanAsync(new() { SourceRoots = [temp.Root] }, null, new CancellationToken(true));
        Assert.True(result.Cancelled);
        Assert.Empty(result.Projects);
    }

    [Fact]
    public async Task MissingKnownFolderKeepsIdentityAndFavorite()
    {
        using var temp = new TestDirectory();
        var missing = Path.Combine(temp.Root, "missing");
        var id = Guid.NewGuid();
        var store = new MemoryStore { State = new() { SourceRoots = [temp.Root], Projects = [new(id, missing, "My project", true)] } };
        var service = new ProjectLibraryService(store, new ProjectDiscoveryService());
        await service.InitializeAsync();
        await service.RefreshAsync(null, TestContext.Current.CancellationToken);
        var project = Assert.Single(service.Entries());
        Assert.Equal(id, project.Id);
        Assert.True(project.IsFavorite);
        Assert.Equal("My project", project.Name);
        Assert.Equal(FolderAvailability.Missing, project.Availability);
    }

    [Fact]
    public async Task InaccessibleResultDoesNotEraseSavedMetadata()
    {
        var store = MemoryStore.Samples();
        var first = store.State.Projects[0];
        var discovery = new FixedDiscovery(new([new(first.Path, [], [], false, FolderAvailability.Inaccessible)], ["Access denied"], false));
        var service = new ProjectLibraryService(store, discovery);
        await service.InitializeAsync();
        await service.RefreshAsync(null, TestContext.Current.CancellationToken);
        Assert.Equal(first, service.State.Projects[0]);
        Assert.Equal(FolderAvailability.Inaccessible, service.Entries().Single(p => p.Id == first.Id).Availability);
        Assert.Contains("Rust", service.Entries().Single(p => p.Id == first.Id).Technologies);
    }

    [Fact]
    public async Task ConcurrentMutationsSurviveRestartWithStableIds()
    {
        using var temp = new TestDirectory();
        var repo = temp.Folder("repo");
        temp.File("repo/Cargo.toml");
        var data = temp.Folder("data");
        var service = new ProjectLibraryService(new JsonLibraryStore(data), new ProjectDiscoveryService());
        await service.InitializeAsync();
        await service.ConfigureAsync([temp.Root], [], 3, "Dark");
        await service.AddAsync(repo, TestContext.Current.CancellationToken);
        var id = Assert.Single(service.State.Projects).Id;
        await Task.WhenAll(service.SetFavoriteAsync(id, true), service.RenameAsync(id, "Renamed"),
            service.ConfigureAsync([temp.Root], [], 2, "Light"));
        await service.RefreshAsync(null, TestContext.Current.CancellationToken);
        var restarted = new ProjectLibraryService(new JsonLibraryStore(data), new ProjectDiscoveryService());
        await restarted.InitializeAsync();
        var saved = Assert.Single(restarted.State.Projects);
        Assert.Equal(id, saved.Id);
        Assert.True(saved.IsFavorite);
        Assert.Equal("Renamed", saved.DisplayName);
        Assert.Equal("Light", restarted.State.Theme);
        Assert.Equal(2, restarted.State.DiscoveryDepth);
        Assert.Contains("Rust", Assert.Single(restarted.Entries()).Technologies);
    }

    [Fact]
    public async Task RemovingAutomaticParentExcludesDescendantsButKeepsManualChildren()
    {
        using var temp = new TestDirectory();
        var parent = temp.Folder("repo");
        var child = temp.Folder("repo/manual");
        temp.File("repo/Cargo.toml");
        var store = new MemoryStore { State = new() { SourceRoots = [temp.Root] } };
        var service = new ProjectLibraryService(store, new ProjectDiscoveryService());
        await service.InitializeAsync();
        await service.RefreshAsync(null, TestContext.Current.CancellationToken);
        var parentId = Assert.Single(service.State.Projects).Id;
        await service.AddAsync(child, TestContext.Current.CancellationToken);
        await service.RemoveAsync(parentId);
        await service.RefreshAsync(null, TestContext.Current.CancellationToken);
        Assert.Equal(child, Assert.Single(service.State.Projects).Path);
        Assert.Contains(parent, service.State.Exclusions);
        await service.ConfigureAsync([temp.Root], [], 3, "Dark");
        await service.RefreshAsync(null, TestContext.Current.CancellationToken);
        Assert.Equal(2, service.State.Projects.Length);
    }

    [Fact]
    public async Task CorruptPrimaryIsProtectedAndRecoveryPreservesOriginal()
    {
        using var temp = new TestDirectory();
        var store = new JsonLibraryStore(temp.Root);
        await store.LoadAsync();
        await store.SaveAsync(new() { Theme = "Light" });
        await store.SaveAsync(new() { Theme = "Dark" });
        var metadata = temp.File("library.json", "{broken");
        var loaded = await store.LoadAsync();
        Assert.False(loaded.CanWrite);
        Assert.True(loaded.CanRecover);
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.SaveAsync(new()));
        Assert.Equal("{broken", await System.IO.File.ReadAllTextAsync(metadata, TestContext.Current.CancellationToken));
        await store.RecoverBackupAsync();
        loaded = await store.LoadAsync();
        Assert.True(loaded.CanWrite);
        Assert.Equal("Light", loaded.State.Theme);
        var preserved = Assert.Single(Directory.GetFiles(temp.Root, "library.json.preserved-*"));
        Assert.Equal("{broken", await System.IO.File.ReadAllTextAsync(preserved, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task NewerSchemaNeverGetsOverwrittenOrRecovered()
    {
        using var temp = new TestDirectory();
        var store = new JsonLibraryStore(temp.Root);
        await store.LoadAsync();
        await store.SaveAsync(new());
        await store.SaveAsync(new());
        var contents = JsonSerializer.Serialize(new LibraryState { SchemaVersion = 999 });
        temp.File("library.json", contents);
        var loaded = await store.LoadAsync();
        Assert.False(loaded.CanWrite);
        Assert.False(loaded.CanRecover);
        await Assert.ThrowsAnyAsync<IOException>(() => store.RecoverBackupAsync());
        Assert.Equal(contents, await System.IO.File.ReadAllTextAsync(Path.Combine(temp.Root, "library.json"), TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task InvalidCacheDoesNotBlockValidMetadata()
    {
        using var temp = new TestDirectory();
        var store = new JsonLibraryStore(temp.Root);
        await store.LoadAsync();
        await store.SaveAsync(new());
        temp.File("discovery-cache.json", "[null]");
        var loaded = await store.LoadAsync();
        Assert.True(loaded.CanWrite);
        Assert.Empty(loaded.Cache);
        Assert.NotNull(loaded.Warning);
    }

    [Fact]
    public void ExclusionUsesDirectoryBoundaries()
    {
        Assert.True(ProjectPaths.Contains(@"K:\Source\Repo", @"k:\source\repo\child"));
        Assert.False(ProjectPaths.Contains(@"K:\Source\Repo", @"K:\Source\Repository"));
    }
}


