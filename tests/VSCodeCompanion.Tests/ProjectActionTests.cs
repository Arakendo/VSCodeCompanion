using System.ComponentModel;
using System.Diagnostics;
using VSCodeCompanion.App.ViewModels;
using VSCodeCompanion.Core;
using VSCodeCompanion.Infrastructure;
using Xunit;

namespace VSCodeCompanion.Tests;

public class ProjectActionTests
{
    private static readonly InstalledTools Tools = new(@"C:\Tools\Code.exe", @"C:\Tools\wt.exe", @"C:\Tools\pwsh.exe", @"C:\Windows\explorer.exe");

    [Theory]
    [InlineData(@"K:\Source\Folder With Spaces")]
    [InlineData(@"K:\Source\[project] & $(literal); name")]
    [InlineData(@"K:\Source\comma,name")]
    public void EditorPathRemainsOneLiteralArgument(string path)
    {
        var (request, _) = WindowsProjectLauncher.BuildRequest(path, LaunchTarget.Editor, new(), Tools);
        Assert.False(request.UseShellExecute);
        Assert.Equal(path, request.WorkingDirectory);
        Assert.Equal(["--new-window", path], request.ArgumentList);
        Assert.Empty(request.Arguments);
    }

    [Fact]
    public void CustomEditorReceivesOnlyFolder()
    {
        var settings = new LaunchPreferences { EditorExecutable = @"C:\Other Editor\editor.exe" };
        var (request, _) = WindowsProjectLauncher.BuildRequest(@"K:\Source\project", LaunchTarget.Editor, settings, Tools);
        Assert.Equal(settings.EditorExecutable, request.FileName);
        Assert.Equal([@"K:\Source\project"], request.ArgumentList);
    }

    [Theory]
    [InlineData("code.cmd")]
    [InlineData(@"C:\Tools\code.cmd")]
    [InlineData(@"C:\Tools\script.ps1")]
    public void ShellWrappersCannotBeConfiguredAsEditors(string executable) =>
        Assert.Throws<ArgumentException>(() => new LaunchPreferences { EditorExecutable = executable }.Validate());

    [Fact]
    public void TerminalSemicolonPathUsesWorkingDirectoryWithoutCommandText()
    {
        var path = @"K:\Source\folder; new-tab & $(literal)";
        var (request, tool) = WindowsProjectLauncher.BuildRequest(path, LaunchTarget.Terminal, new(), Tools);
        Assert.Equal("PowerShell", tool);
        Assert.Equal(Tools.PowerShell, request.FileName);
        Assert.Equal(path, request.WorkingDirectory);
        Assert.Equal(["-NoLogo", "-NoProfile", "-NoExit"], request.ArgumentList);
    }

    [Fact]
    public void WindowsTerminalGetsStructuredStartingDirectory()
    {
        var (request, tool) = WindowsProjectLauncher.BuildRequest(@"K:\Source\space here", LaunchTarget.Terminal, new(), Tools);
        Assert.Equal("Windows Terminal", tool);
        Assert.Equal(["-w", "new", "new-tab", "-d", @"K:\Source\space here", Tools.PowerShell!, "-NoLogo", "-NoProfile", "-NoExit"], request.ArgumentList);
    }

    [Fact]
    public void AutomaticTerminalFallsBackButExplicitMissingToolReportsSettings()
    {
        var missingTerminal = Tools with { WindowsTerminal = null };
        var (_, tool) = WindowsProjectLauncher.BuildRequest(@"K:\Source", LaunchTarget.Terminal, new(), missingTerminal);
        Assert.Equal("PowerShell", tool);
        var error = Assert.Throws<FileNotFoundException>(() => WindowsProjectLauncher.BuildRequest(@"K:\Source", LaunchTarget.Terminal,
            new() { Terminal = "Windows Terminal" }, missingTerminal));
        Assert.Contains("launch settings", error.Message);
    }

    [Fact]
    public async Task MissingFolderPreventsProcessCreation()
    {
        using var temp = new TestDirectory();
        var starter = new RecordingStarter();
        var launcher = new WindowsProjectLauncher(new FixedTools(Tools), starter);
        await Assert.ThrowsAsync<DirectoryNotFoundException>(() =>
            launcher.LaunchAsync(Path.Combine(temp.Root, "missing"), LaunchTarget.Editor, new()));
        Assert.Null(starter.Request);
    }

    [Fact]
    public async Task LauncherChecksExecutableAndWrapsProcessFailures()
    {
        using var temp = new TestDirectory();
        var executable = temp.File("editor.exe");
        var path = temp.Folder("repo & [literal]");
        var starter = new RecordingStarter();
        var launcher = new WindowsProjectLauncher(new FixedTools(Tools), starter);
        var settings = new LaunchPreferences { EditorExecutable = executable };
        await launcher.LaunchAsync(path, LaunchTarget.Editor, settings);
        Assert.Equal(path, starter.Request!.WorkingDirectory);
        Assert.Equal([path], starter.Request.ArgumentList);
        starter.Fail = true;
        var error = await Assert.ThrowsAsync<IOException>(() => launcher.LaunchAsync(path, LaunchTarget.Editor, settings));
        Assert.Contains("Check launch settings", error.Message);
    }

    [Fact]
    public async Task LastOpenedChangesOnlyAfterSuccessfulLaunch()
    {
        var store = MemoryStore.Samples();
        var launcher = new FakeLauncher { Fail = true };
        var service = new ProjectLibraryService(store, new FixedDiscovery(new([], [], false)));
        var vm = new MainWindowViewModel(service, launcher, new GitStatusService(new FakeGitReader()));
        await vm.InitializeAsync(scan: false);
        var id = vm.SelectedProject!.Entry.Id;
        await vm.OpenEditorCommand.ExecuteAsync(null);
        Assert.Null(service.State.Projects.Single(p => p.Id == id).LastOpenedUtc);
        Assert.Contains("could not start", vm.Notice);
        launcher.Fail = false;
        await vm.OpenEditorCommand.ExecuteAsync(null);
        Assert.NotNull(service.State.Projects.Single(p => p.Id == id).LastOpenedUtc);
        Assert.Equal(2, launcher.Calls);
    }

    [Fact]
    public async Task SuccessfulLaunchWithFailedTimestampSaveReportsBothOutcomes()
    {
        var store = MemoryStore.Samples();
        var launcher = new FakeLauncher();
        var service = new ProjectLibraryService(store, new FixedDiscovery(new([], [], false)));
        var vm = new MainWindowViewModel(service, launcher, new GitStatusService(new FakeGitReader()));
        await vm.InitializeAsync(scan: false);
        store.FailWrites = true;
        await vm.OpenEditorCommand.ExecuteAsync(null);
        Assert.Equal(1, launcher.Calls);
        Assert.Equal("Opened in Test editor", vm.StatusMessage);
        Assert.Contains("last-opened time could not be saved", vm.Notice);
        Assert.All(store.State.Projects, project => Assert.Null(project.LastOpenedUtc));
    }

    [Fact]
    public async Task RelocationPreservesIdentityAndMetadataAcrossRestart()
    {
        using var temp = new TestDirectory();
        var old = temp.Folder("old");
        temp.File("old/Cargo.toml");
        var data = temp.Folder("settings");
        var service = new ProjectLibraryService(new JsonLibraryStore(data), new ProjectDiscoveryService());
        await service.InitializeAsync();
        await service.AddAsync(old, TestContext.Current.CancellationToken);
        var id = Assert.Single(service.State.Projects).Id;
        await service.SetFavoriteAsync(id, true);
        await service.RenameAsync(id, "My library");
        await service.RecordOpenedAsync(id);
        var before = Assert.Single(service.State.Projects);
        var destination = Path.Combine(temp.Root, "new location & [files]");
        Directory.Move(old, destination);
        await service.RelocateAsync(id, destination, TestContext.Current.CancellationToken);
        var restart = new ProjectLibraryService(new JsonLibraryStore(data), new ProjectDiscoveryService());
        await restart.InitializeAsync();
        Assert.Equal(before with { Path = destination, IsManual = true }, Assert.Single(restart.State.Projects));
        Assert.Contains("Rust", Assert.Single(restart.Entries()).Technologies);
        Assert.False(Directory.Exists(old));
    }

    [Fact]
    public async Task RelocationRejectsDuplicateOrMissingDestination()
    {
        using var temp = new TestDirectory();
        var store = new MemoryStore { State = new() { SourceRoots = [] } };
        var service = new ProjectLibraryService(store, new ProjectDiscoveryService());
        await service.InitializeAsync();
        await service.AddAsync(temp.Folder("first"), TestContext.Current.CancellationToken);
        await service.AddAsync(temp.Folder("second"), TestContext.Current.CancellationToken);
        var before = service.State;
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.RelocateAsync(before.Projects[0].Id,
            before.Projects[1].Path, TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<IOException>(() => service.RelocateAsync(before.Projects[0].Id,
            Path.Combine(temp.Root, "missing"), TestContext.Current.CancellationToken));
        Assert.Same(before, service.State);
    }

    [Fact]
    public async Task ExistingLibraryGetsDefaultLaunchSettingsAndPersistsCustomPreferences()
    {
        using var temp = new TestDirectory();
        temp.File("library.json", """{"SchemaVersion":1,"SourceRoots":[],"Projects":[]}""");
        var service = new ProjectLibraryService(new JsonLibraryStore(temp.Root), new ProjectDiscoveryService());
        await service.InitializeAsync();
        Assert.True(service.CanWrite);
        Assert.Equal("Automatic", service.State.Launch.Terminal);
        var preferences = new LaunchPreferences { EditorExecutable = @"C:\Editors\Editor.exe", Terminal = "PowerShell" };
        await service.ConfigureAsync([], [], 3, "Dark", preferences);
        var loaded = await new JsonLibraryStore(temp.Root).LoadAsync();
        Assert.Equal(preferences, loaded.State.Launch);
    }

    private sealed class FixedTools(InstalledTools tools) : IToolLocator { public InstalledTools Locate() => tools; }
    private sealed class RecordingStarter : IProcessStarter
    {
        public ProcessStartInfo? Request { get; private set; }
        public bool Fail { get; set; }
        public void Start(ProcessStartInfo request)
        {
            if (Fail) throw new Win32Exception(5);
            Request = request;
        }
    }
}


