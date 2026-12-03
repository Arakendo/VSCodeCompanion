using VSCodeCompanion.App.ViewModels;
using VSCodeCompanion.Core;
using VSCodeCompanion.Infrastructure;
using Xunit;

namespace VSCodeCompanion.Tests;

public class ProjectCheckTests
{
    [Fact]
    public async Task CheckAllIgnoresFiltersInspectsBeforeCheckingAndPersistsReports()
    {
        using var temp = new TestDirectory();
        var dotnet = temp.Folder("dotnet");
        var node = temp.Folder("node");
        temp.File("dotnet/app.csproj", "<Project />");
        temp.File("node/package.json", "{}");
        var store = new JsonLibraryStore(temp.Folder("state"));
        await store.LoadAsync();
        await store.SaveAsync(new() { SourceRoots = [], Projects = [new(Guid.NewGuid(), dotnet), new(Guid.NewGuid(), node)] });
        var reader = new Reader();
        var vm = new MainWindowViewModel(new(store, new ProjectDiscoveryService()), new FakeLauncher(), new(new FakeGitReader()), reader);
        await vm.InitializeAsync(false);
        vm.SearchText = "no matches";
        await vm.CheckAllProjectsCommand.ExecuteAsync(null);
        Assert.Equal(1, reader.Calls);
        Assert.Contains("app.csproj", reader.Project!.Components);
        Assert.Contains("2/2", vm.CheckProgress);
        var restored = new MainWindowViewModel(new(new JsonLibraryStore(temp.Folder("state")), new ProjectDiscoveryService()), new FakeLauncher(), new(new FakeGitReader()), reader);
        await restored.InitializeAsync(false);
        Assert.Equal(1, reader.Calls); // Startup never performs network checks.
        var supported = restored.Projects.Single(p => p.DirectoryPath == dotnet);
        Assert.NotNull(supported.Dependencies);
        Assert.Contains("May be stale", supported.DependencyFreshness);
        Assert.Equal(reader.Report.CheckedUtc, supported.Dependencies.CheckedUtc);
        var unsupported = restored.Projects.Single(p => p.DirectoryPath == node);
        Assert.False(unsupported.Dependencies!.Supported);
        Assert.False(unsupported.Dependencies.IsClear);
        Assert.Equal("Not supported", unsupported.Dependencies.Summary);
        await restored.RefreshCommand.ExecuteAsync(null);
        Assert.NotNull(restored.Projects.Single(p => p.DirectoryPath == dotnet).Dependencies);
    }

    [Fact]
    public async Task CancellationRetainsPreviousReportAndStopsBatch()
    {
        using var temp = new TestDirectory();
        var path = temp.Folder("project");
        temp.File("project/app.csproj", "<Project />");
        var old = new DependencyReport(DateTimeOffset.UtcNow.AddDays(-1), [], ["Previous snapshot"]);
        var store = new MemoryStore { State = new() { SourceRoots = [], Projects = [new(Guid.NewGuid(), path)] },
            Cache = [new(path, [".NET"], ["app.csproj"], false, Dependencies: old)] };
        var reader = new BlockingReader();
        var vm = new MainWindowViewModel(new(store, new ProjectDiscoveryService()), new FakeLauncher(), new(new FakeGitReader()), reader);
        await vm.InitializeAsync(false);
        var checking = vm.CheckSelectedProjectCommand.ExecuteAsync(null);
        await reader.Started.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        vm.CancelProjectChecksCommand.Execute(null);
        await checking;
        Assert.Equal(old.CheckedUtc, vm.SelectedProject!.Dependencies!.CheckedUtc);
        Assert.Contains("cancelled", vm.CheckProgress);
        Assert.False(vm.IsCheckingProjects);
        Assert.False(vm.IsBusy);
    }

    private sealed class Reader : IDependencyHealthReader
    {
        public int Calls;
        public ProjectEntry? Project;
        public DependencyReport Report = new(DateTimeOffset.UtcNow, [new("Example", "1.0", true, "app.csproj", "2.0", [])], []);
        public Task<DependencyReport> CheckAsync(ProjectEntry project, CancellationToken token)
        { Calls++; Project = project; return Task.FromResult(Report); }
    }
    private sealed class BlockingReader : IDependencyHealthReader
    {
        public TaskCompletionSource Started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public async Task<DependencyReport> CheckAsync(ProjectEntry project, CancellationToken token)
        { Started.TrySetResult(); await Task.Delay(Timeout.Infinite, token); throw new InvalidOperationException(); }
    }
}
