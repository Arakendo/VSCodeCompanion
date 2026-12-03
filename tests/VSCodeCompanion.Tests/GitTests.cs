using System.Diagnostics;
using VSCodeCompanion.Core;
using VSCodeCompanion.Infrastructure;
using Xunit;
using Avalonia.Headless.XUnit;
using VSCodeCompanion.App.ViewModels;

namespace VSCodeCompanion.Tests;

public class GitTests
{
    [Fact]
    public void DetailedParserCountsBothSidesAndPreservesRenameAndConflictPaths()
    {
        var parsed = GitPorcelainParser.ParseDetails("# branch.oid abc\0# branch.head main\0# branch.upstream origin/main\0# branch.ab +2 -3\0" +
            "1 MM N... 100644 100644 100644 abc abc both.txt\0" +
            "2 R. N... 100644 100644 100644 abc abc R100 new name\0? old name\0" +
            "? untracked.txt\0u UU N... 100644 100644 100644 100644 abc abc abc conflict.txt\0");
        Assert.Equal(2, parsed.Status.StagedCount);
        Assert.Equal(1, parsed.Status.ModifiedCount);
        Assert.Equal(1, parsed.Status.UntrackedCount);
        Assert.Equal(1, parsed.Status.ConflictCount);
        Assert.Equal("origin/main", parsed.Status.Upstream);
        Assert.Equal(2, parsed.Status.Ahead);
        Assert.Equal(3, parsed.Status.Behind);
        Assert.Equal("? old name", parsed.Changes.Single(c => c.OriginalPath is not null).OriginalPath);
        Assert.Equal(4, parsed.Changes.Length);
        var unknown = GitPorcelainParser.Parse("# branch.oid abc\0# branch.head main\0# branch.ab +? -?\0");
        Assert.Null(unknown.Ahead);
        Assert.Null(unknown.Behind);
    }

    [Fact]
    public async Task OverviewReadsDivergenceHistoryAndIndividualUntrackedFiles()
    {
        using var temp = new TestDirectory();
        var repo = temp.Folder("overview repo");
        await Git(repo, "init", "-b", "main");
        var tracked = Path.Combine(repo, "tracked.txt");
        await File.WriteAllTextAsync(tracked, "initial", Token);
        await Git(repo, "add", "."); await Git(repo, "commit", "-m", "Initial ü subject");
        await Git(repo, "branch", "upstream");
        await Git(repo, "branch", "--set-upstream-to=upstream", "main");
        await File.WriteAllTextAsync(tracked, "main", Token);
        await Git(repo, "commit", "-am", "Main change");
        await Git(repo, "checkout", "upstream");
        await File.WriteAllTextAsync(Path.Combine(repo, "upstream.txt"), "upstream", Token);
        await Git(repo, "add", "."); await Git(repo, "commit", "-m", "Upstream change");
        await Git(repo, "checkout", "main");
        await File.WriteAllTextAsync(tracked, "staged", Token); await Git(repo, "add", "tracked.txt");
        await File.WriteAllTextAsync(tracked, "unstaged", Token);
        Directory.CreateDirectory(Path.Combine(repo, "new folder"));
        await File.WriteAllTextAsync(Path.Combine(repo, "new folder", "one.txt"), "one", Token);
        await File.WriteAllTextAsync(Path.Combine(repo, "new folder", "two.txt"), "two", Token);
        var report = await new GitOverviewReader().ReadAsync(repo, Token);
        Assert.Empty(report.Warnings);
        Assert.Equal(1, report.Status.Ahead);
        Assert.Equal(1, report.Status.Behind);
        Assert.Equal(1, report.Status.StagedCount);
        Assert.Equal(1, report.Status.ModifiedCount);
        Assert.Equal(2, report.Status.UntrackedCount);
        Assert.Equal(3, report.Changes.Length);
        Assert.Equal("Main change", report.Commits[0].Subject);
        Assert.Equal("Initial ü subject", report.Commits[1].Subject);
        Assert.Equal("Companion Tests", report.Commits[0].Author);
        await Git(repo, "checkout", "--detach");
        Assert.True((await new GitOverviewReader().ReadAsync(repo, Token)).Status.IsDetached);
    }

    [Fact]
    public async Task UnbornOverviewHasNoHistoryAndNoUpstream()
    {
        using var temp = new TestDirectory();
        await Git(temp.Root, "init", "-b", "main");
        var report = await new GitOverviewReader().ReadAsync(temp.Root, Token);
        Assert.False(report.Status.HasCommits);
        Assert.Empty(report.Commits);
        Assert.Equal("No upstream configured", report.SyncLabel);
        Assert.Equal("No commits yet", report.LatestCommit);
    }
    [AvaloniaFact]
    public async Task ReplacementRefreshCannotPublishAnOlderResult()
    {
        var store = MemoryStore.Samples();
        store.State = store.State with { Projects = [store.State.Projects[0]] };
        var reader = new LateReader();
        var service = new GitStatusService(reader);
        var vm = new MainWindowViewModel(new ProjectLibraryService(store, new FixedDiscovery(new([], [], false))), new FakeLauncher(), service);
        await vm.InitializeAsync(scan: false);
        var older = vm.RefreshGitAsync(true);
        await reader.Started.Task.WaitAsync(Token);
        var newer = vm.RefreshGitAsync(true);
        reader.Release.SetResult();
        await Task.WhenAll(older, newer);
        Assert.Equal("new", vm.SelectedProject!.Git.Branch);
        Assert.Equal("new", service.Cached(vm.SelectedProject.DirectoryPath)!.Branch);
        Assert.False(vm.IsGitRefreshing);
    }

    [AvaloniaFact]
    public async Task GitFilteringIncludesOverlappingStates()
    {
        var store = MemoryStore.Samples();
        store.State = store.State with { Projects = [store.State.Projects[0]] };
        var reader = new CombinedReader();
        var vm = new MainWindowViewModel(new ProjectLibraryService(store, new FixedDiscovery(new([], [], false))), new FakeLauncher(), new GitStatusService(reader));
        await vm.InitializeAsync(scan: false);
        await vm.RefreshGitAsync(true);
        foreach (var filter in new[] { "Modified", "Untracked", "Detached HEAD" })
        {
            vm.GitFilter = filter;
            Assert.Single(vm.Projects);
        }
        vm.GitFilter = "Clean";
        Assert.Empty(vm.Projects);
    }

    private sealed class CombinedReader : IGitStatusReader
    {
        public Task<GitStatus> ReadAsync(string path, CancellationToken token) =>
            Task.FromResult(new GitStatus(GitAvailability.Available, IsDetached: true, HasTrackedChanges: true, HasUntrackedFiles: true));
    }

    private sealed class LateReader : IGitStatusReader
    {
        public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int calls;
        public async Task<GitStatus> ReadAsync(string path, CancellationToken token)
        {
            if (Interlocked.Increment(ref calls) == 1)
            {
                Started.SetResult();
                await Release.Task; // Deliberately simulate a late result from a cancelled request.
                return new(GitAvailability.Available, "old");
            }
            return new(GitAvailability.Available, "new");
        }
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public void ParserHandlesRenameSourceAndIndependentStates()
    {
        var status = GitPorcelainParser.Parse("# branch.oid abc\0# branch.head (detached)\0" +
            "2 R. N... 100644 100644 100644 abc abc R100 new name\0? misleading source\n# branch.head fake\0" +
            "? actual untracked\0u UU N... 100644 100644 100644 100644 abc abc abc conflict\0");
        Assert.True(status.IsDetached);
        Assert.True(status.HasTrackedChanges);
        Assert.True(status.HasUntrackedFiles);
        Assert.True(status.HasConflicts);
        Assert.Null(status.Branch);
    }

    [Fact]
    public void RenameSourceCannotPretendToBeUntracked()
    {
        var status = GitPorcelainParser.Parse("# branch.oid abc\0# branch.head main\0" +
            "2 R. N... 100644 100644 100644 abc abc R100 destination\0? source\0");
        Assert.True(status.HasTrackedChanges);
        Assert.False(status.HasUntrackedFiles);
    }

    [Fact]
    public void SubmoduleFlagsArePreserved()
    {
        var status = GitPorcelainParser.Parse("# branch.oid abc\0# branch.head main\0" +
            "1 .M SCMU 160000 160000 160000 abc abc submodule\0");
        Assert.True(status.HasTrackedChanges);
        Assert.True(status.HasUntrackedFiles);
    }

    [Theory]
    [InlineData("")]
    [InlineData("# branch.head main\0")]
    [InlineData("# branch.oid abc\0# branch.head main")]
    [InlineData("# branch.oid abc\0# branch.head main\0garbage\0")]
    public void IncompleteOrInvalidOutputCannotAppearClean(string output) =>
        Assert.Throws<FormatException>(() => GitPorcelainParser.Parse(output));

    [Fact]
    public async Task RealRepositoryReportsUnbornCleanModifiedUntrackedAndDetached()
    {
        using var temp = new TestDirectory();
        var repo = temp.Folder("repo with spaces & [brackets]");
        await Git(repo, "init", "-b", "main");
        var reader = new GitStatusReader();
        var status = await reader.ReadAsync(repo, Token);
        Assert.Equal(GitAvailability.Available, status.Availability);
        Assert.False(status.HasCommits);
        Assert.Equal("main", status.Branch);
        await File.WriteAllTextAsync(Path.Combine(repo, "tracked.txt"), "first", Token);
        status = await reader.ReadAsync(repo, Token);
        Assert.True(status.HasUntrackedFiles);
        await Git(repo, "add", ".");
        await Git(repo, "commit", "-m", "initial");
        status = await reader.ReadAsync(repo, Token);
        Assert.True(status.HasCommits);
        Assert.False(status.HasTrackedChanges);
        Assert.False(status.HasUntrackedFiles);
        await Git(repo, "checkout", "--detach");
        await File.WriteAllTextAsync(Path.Combine(repo, "tracked.txt"), "changed", Token);
        await File.WriteAllTextAsync(Path.Combine(repo, "untracked [ü].txt"), "new", Token);
        status = await reader.ReadAsync(repo, Token);
        Assert.True(status.IsDetached);
        Assert.True(status.HasTrackedChanges);
        Assert.True(status.HasUntrackedFiles);
    }

    [Fact]
    public async Task RealRenameAndWorktreeAreRecognized()
    {
        using var temp = new TestDirectory();
        var repo = temp.Folder("main");
        await Git(repo, "init", "-b", "main");
        await File.WriteAllTextAsync(Path.Combine(repo, "old name.txt"), "content", Token);
        await Git(repo, "add", ".");
        await Git(repo, "commit", "-m", "initial");
        await Git(repo, "mv", "old name.txt", "new [ü] name.txt");
        var reader = new GitStatusReader();
        Assert.True((await reader.ReadAsync(repo, Token)).HasTrackedChanges);
        var worktree = Path.Combine(temp.Root, "worktree");
        await Git(repo, "worktree", "add", "-b", "feature", worktree);
        Assert.True(File.Exists(Path.Combine(worktree, ".git")));
        var status = await reader.ReadAsync(worktree, Token);
        Assert.Equal("feature", status.Branch);
        Assert.False(status.HasTrackedChanges);
    }

    [Fact]
    public async Task NonRepositoryMissingGitAndMissingFolderAreDifferent()
    {
        using var temp = new TestDirectory();
        Assert.Equal(GitAvailability.NotRepository, (await new GitStatusReader().ReadAsync(temp.Root, Token)).Availability);
        var missingTool = await new GitStatusReader(Path.Combine(temp.Root, "missing-git.exe")).ReadAsync(temp.Root, Token);
        Assert.Equal(GitAvailability.Unavailable, missingTool.Availability);
        Assert.NotNull(missingTool.Error);
        Assert.Equal(GitAvailability.Unavailable, (await new GitStatusReader().ReadAsync(Path.Combine(temp.Root, "missing"), Token)).Availability);
    }

    [Fact]
    public void RequestDisablesOptionalWritesPromptsAndFsmonitor()
    {
        var request = GitStatusReader.BuildRequest("git", @"K:\Source\repo");
        Assert.Contains("--no-optional-locks", request.ArgumentList);
        Assert.Contains("core.fsmonitor=false", request.ArgumentList);
        Assert.Contains("-z", request.ArgumentList);
        Assert.Equal("0", request.Environment["GIT_TERMINAL_PROMPT"]);
        Assert.Equal("0", request.Environment["GIT_OPTIONAL_LOCKS"]);
        Assert.Equal("1", request.Environment["GIT_NO_LAZY_FETCH"]);
        Assert.Equal(@"K:\Source\repo", request.WorkingDirectory);
    }

    [Fact]
    public async Task CacheExpiresAndForcedRefreshBypassesIt()
    {
        var clock = new TestClock();
        var reader = new CountingReader();
        var service = new GitStatusService(reader, clock);
        await service.GetAsync(@"K:\Source\repo", false, Token);
        await service.GetAsync(@"k:\source\REPO", false, Token);
        Assert.Equal(1, reader.Calls);
        clock.Now += TimeSpan.FromSeconds(31);
        await service.GetAsync(@"K:\Source\repo", false, Token);
        await service.GetAsync(@"K:\Source\repo", true, Token);
        Assert.Equal(3, reader.Calls);
    }

    [Fact]
    public async Task ConcurrentRequestsAreBoundedAndDuplicatePathsCoalesce()
    {
        var reader = new CountingReader();
        var service = new GitStatusService(reader);
        await Task.WhenAll(Enumerable.Range(0, 12).Select(i => service.GetAsync($@"K:\Source\repo{i}", false, Token)));
        Assert.InRange(reader.Maximum, 2, 4);
        reader.Calls = 0;
        await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => service.GetAsync(@"K:\Source\same", false, Token)));
        Assert.Equal(1, reader.Calls);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CancellationAndTimeoutReapTheProcessTree(bool timeout)
    {
        using var temp = new TestDirectory();
        var pidFile = Path.Combine(temp.Root, "pids");
        var request = Probe(pidFile);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(Token);
        var task = BoundedProcessRunner.RunAsync(request, timeout ? TimeSpan.FromSeconds(2) : TimeSpan.FromSeconds(20), cancellation.Token);
        for (var attempt = 0; !File.Exists(pidFile) && attempt < 100; attempt++) await Task.Delay(20, Token);
        var pids = (await File.ReadAllTextAsync(pidFile, Token)).Split(',').Select(int.Parse).ToArray();
        try
        {
            if (timeout) await Assert.ThrowsAsync<TimeoutException>(() => task);
            else
            {
                await cancellation.CancelAsync();
                await Assert.ThrowsAnyAsync<OperationCanceledException>(() => task);
            }
            Assert.All(pids, pid => Assert.False(IsRunning(pid), $"Process {pid} survived cancellation."));
        }
        finally
        {
            foreach (var pid in pids)
                try { using var process = Process.GetProcessById(pid); if (!process.HasExited) process.Kill(true); }
                catch (ArgumentException) { }
        }
    }

    [Fact]
    public async Task ExcessiveOutputTerminatesInsteadOfHanging()
    {
        var error = await Assert.ThrowsAsync<IOException>(() =>
            BoundedProcessRunner.RunAsync(Probe("flood"), TimeSpan.FromSeconds(10), Token));
        Assert.Contains("inspection limit", error.Message);
    }

    private static ProcessStartInfo Probe(string argument)
    {
        var request = new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory, "ProcessProbe", "VSCodeCompanion.ProcessProbe.exe"));
        request.ArgumentList.Add(argument);
        return request;
    }

    private static bool IsRunning(int pid)
    {
        try { using var process = Process.GetProcessById(pid); return !process.HasExited; }
        catch (ArgumentException) { return false; }
    }

    private static async Task Git(string folder, params string[] arguments)
    {
        var request = GitStatusReader.BuildRequest("git", folder);
        request.ArgumentList.Clear();
        foreach (var argument in new[] { "-c", "user.name=Companion Tests", "-c", "user.email=tests@example.invalid",
            "-c", "commit.gpgsign=false", "-c", $"core.hooksPath={Path.Combine(folder, "empty-hooks")}" }.Concat(arguments))
            request.ArgumentList.Add(argument);
        request.Environment["GIT_CONFIG_NOSYSTEM"] = "1";
        request.Environment["GIT_CONFIG_GLOBAL"] = "NUL";
        var result = await BoundedProcessRunner.RunAsync(request, TimeSpan.FromSeconds(15), Token);
        Assert.True(result.ExitCode == 0, result.Error);
    }

    private sealed class TestClock : TimeProvider
    {
        public DateTimeOffset Now = DateTimeOffset.UtcNow;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class CountingReader : IGitStatusReader
    {
        public int Calls;
        public int Maximum;
        private int active;
        public async Task<GitStatus> ReadAsync(string path, CancellationToken token)
        {
            Interlocked.Increment(ref Calls);
            var count = Interlocked.Increment(ref active);
            lock (this) Maximum = Math.Max(Maximum, count);
            try { await Task.Delay(40, token); return new(GitAvailability.Available, "main"); }
            finally { Interlocked.Decrement(ref active); }
        }
    }
}

