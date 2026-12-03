using Avalonia.Headless.XUnit;
using VSCodeCompanion.App.ViewModels;
using VSCodeCompanion.Core;
using VSCodeCompanion.Infrastructure;
using Xunit;

namespace VSCodeCompanion.Tests;

public class ReleaseTests
{
    [AvaloniaFact]
    public async Task CachedProjectCanLaunchDuringScanAndShutdownWaitsForCancellation()
    {
        var store = MemoryStore.Samples();
        var discovery = new PausedDiscovery();
        var launcher = new FakeLauncher();
        var vm = new MainWindowViewModel(new ProjectLibraryService(store, discovery), launcher, new GitStatusService(new FakeGitReader()));
        await vm.InitializeAsync(scan: false);
        var refresh = vm.RefreshCommand.ExecuteAsync(null);
        await discovery.Started.Task;
        Assert.True(vm.IsScanning);
        Assert.True(vm.CanLaunch);
        await vm.OpenEditorCommand.ExecuteAsync(null);
        Assert.Equal(1, launcher.Calls);
        Assert.Contains(store.State.Projects, p => p.LastOpenedUtc.HasValue);
        var shutdown = vm.ShutdownAsync();
        Assert.False(vm.CanLaunch);
        Assert.False(shutdown.IsCompleted);
        discovery.Finish.TrySetResult();
        await Task.WhenAll(shutdown, refresh);
        Assert.True(discovery.WasCancelled);
        Assert.False(vm.IsBusy);
        Assert.False(vm.IsGitRefreshing);
    }

    [Theory]
    [InlineData("[]")]
    [InlineData("{\"SchemaVersion\":\"one\"}")]
    public async Task InvalidJsonShapePreservesMetadataAndOffersRecovery(string invalid)
    {
        using var folder = new TestDirectory();
        var store = new JsonLibraryStore(folder.Root);
        await store.LoadAsync();
        await store.SaveAsync(new());
        await store.SaveAsync(new() { Theme = "Light" });
        folder.File("library.json", invalid);
        var loaded = await store.LoadAsync();
        Assert.False(loaded.CanWrite);
        Assert.True(loaded.CanRecover);
        Assert.Equal(invalid, await File.ReadAllTextAsync(Path.Combine(folder.Root, "library.json"), TestContext.Current.CancellationToken));
        await store.RecoverBackupAsync();
        Assert.True((await store.LoadAsync()).CanWrite);
    }

    [Fact]
    public void LogsRotateAndRemainBounded()
    {
        using var folder = new TestDirectory();
        var log = new RotatingLog(folder.Root);
        Parallel.For(0, 200, i => log.Write("test", new string('x', 5000)));
        var files = Directory.GetFiles(folder.Root);
        Assert.Equal(2, files.Length);
        Assert.All(files, path => Assert.InRange(new FileInfo(path).Length, 1, 262144));
    }

    private sealed class PausedDiscovery : IProjectDiscovery
    {
        public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Finish { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public bool WasCancelled { get; private set; }
        public async Task<ScanResult> ScanAsync(LibraryState state, IProgress<ScanProgress>? progress, CancellationToken token)
        {
            Started.TrySetResult();
            await Finish.Task;
            WasCancelled = token.IsCancellationRequested;
            return new([], [], WasCancelled);
        }
        public Task<DiscoveredProject> InspectAsync(string path, CancellationToken token) => Task.FromResult(new DiscoveredProject(path, [], [], false));
    }
}
