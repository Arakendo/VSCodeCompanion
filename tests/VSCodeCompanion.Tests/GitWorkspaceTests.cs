using Avalonia.Controls;
using Avalonia.Automation;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Avalonia.Headless.XUnit;
using VSCodeCompanion.App.ViewModels;
using VSCodeCompanion.App.Views;
using VSCodeCompanion.Core;
using VSCodeCompanion.Infrastructure;
using Xunit;
namespace VSCodeCompanion.Tests;
public class GitWorkspaceTests
{
    [AvaloniaFact]
    public async Task ImportSavesBeforeUpdatingEditorAndRejectsChangedLocalSnapshot()
    {
        using var temp = new TestDirectory(); var id = Guid.NewGuid(); var store = new BranchNotesStore(temp.Root);
        var vm = new GitWorkspaceViewModel(id, "Project", "repo", new FakeReader(), store);
        await vm.RefreshAsync(); vm.Scratchpad = "Private"; Assert.True(await vm.SaveAsync());
        var original = vm.CaptureNotes()!.Value;
        await Assert.ThrowsAsync<IOException>(() => vm.ImportNotesAsync(original.BranchRef, original.Notes, new(new string('x', 3 * 1024 * 1024), [])));
        Assert.Equal("Private", vm.Scratchpad); Assert.True(vm.CanEditNotes);
        var task = new BranchTask(Guid.NewGuid(), "Imported task", true);
        var recovery = await vm.ImportNotesAsync(original.BranchRef, original.Notes, new("Imported", [task]));
        Assert.True(File.Exists(recovery)); Assert.Equal("Imported", vm.Scratchpad);
        Assert.Equal(task.Id, Assert.Single(vm.Tasks).Id); Assert.Equal("1 / 1", vm.TaskSummary);
        vm.Scratchpad = "New local edit";
        await Assert.ThrowsAsync<IOException>(() => vm.ImportNotesAsync(original.BranchRef, original.Notes, new("Wrong", [])));
        Assert.Equal("New local edit", vm.Scratchpad);
        Assert.True(await vm.CloseAsync());
    }
    [AvaloniaFact]
    public async Task InspectorCollapsesAndTaskSummaryTracksChanges()
    {
        var vm = new GitWorkspaceViewModel(Guid.NewGuid(), "Project", "test", new FakeReader(), new FakeNotes());
        await vm.RefreshAsync();
        var window = new GitWorkspaceWindow { DataContext = vm };
        window.Show(); window.UpdateLayout();
        try
        {
            Assert.Equal("Beginning of history", vm.HistoryBoundary);
            Assert.True(vm.NoTasks);
            vm.NewTaskText = "Review layout"; vm.AddTaskCommand.Execute(null);
            Assert.Equal("0 / 1", vm.TaskSummary);
            vm.Tasks[0].Done = true; Assert.Equal("1 / 1", vm.TaskSummary);
            var button = window.GetVisualDescendants().OfType<Button>().Single(b => AutomationProperties.GetName(b) == "Toggle commit inspector");
            var inspector = window.FindControl<ScrollViewer>("CommitInspector")!;
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.False(inspector.IsVisible);
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.True(inspector.IsVisible);
        }
        finally { await vm.CloseAsync(); window.Close(); }
    }
    [Fact]
    public void MergeGraphKeepsParentsAndContinuesBeyondLoadedPage()
    {
        HistoryCommit C(string id, params string[] parents) => new(id, parents, id, "author", "date");
        var rows = GitGraphLayout.Build([C("merge", "left", "right"), C("left", "root"), C("right", "root")]);
        Assert.Equal(2, rows[0].Segments.Count(s => !s.Upper));
        Assert.NotEqual(rows[1].Lane, rows[2].Lane);
        Assert.All(rows, row => Assert.All(row.Segments, s => { Assert.True(s.FromLane >= 0); Assert.True(s.ToLane >= 0); }));
        Assert.Contains(rows[^1].Segments, s => !s.Upper); // Root is unloaded, not a false terminal.
    }
    [Fact]
    public async Task BranchNotesRoundTripAndRemainSeparateAcrossBranchesAndProjects()
    {
        using var temp = new TestDirectory();
        var store = new BranchNotesStore(temp.Root);
        var id = Guid.NewGuid();
        var notes = new BranchNotes("Unicode notes: café", [new(Guid.NewGuid(), "Review", true)]);
        await store.SaveAsync(id, "refs/heads/feature/one", notes);
        var restored = await new BranchNotesStore(temp.Root).LoadAsync(id, "refs/heads/feature/one");
        Assert.Equal(notes.Scratchpad, restored.Scratchpad);
        Assert.True(Assert.Single(restored.Tasks).Done);
        Assert.Empty((await store.LoadAsync(id, "refs/heads/other")).Tasks);
        Assert.Empty((await store.LoadAsync(Guid.NewGuid(), "refs/heads/feature/one")).Tasks);
    }
    [AvaloniaFact]
    public async Task WorkspaceLoadsAndSaveFailurePreventsBranchSwitchOrClose()
    {
        var store = new FakeNotes();
        var vm = new GitWorkspaceViewModel(Guid.NewGuid(), "Project", "K:\\Source\\test", new FakeReader(), store);
        var window = new GitWorkspaceWindow { DataContext = vm };
        await vm.RefreshAsync();
        window.Show();
        Assert.Equal("main", vm.InspectedBranch);
        vm.Scratchpad = "Keep this";
        store.Fail = true;
        vm.SelectedBranch = vm.Branches[1];
        await vm.InspectCommand.ExecuteAsync(null);
        Assert.Equal("main", vm.InspectedBranch);
        Assert.Equal("Keep this", vm.Scratchpad);
        Assert.False(await vm.CloseAsync());
        store.Fail = false;
        Assert.True(await vm.CloseAsync());
        Assert.Equal("Keep this", store.Saved!.Scratchpad);
        window.Close();
    }
    [Fact]
    public async Task RealBranchInspectionDoesNotCheckoutAndUsesPinnedTip()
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
        var reader = new GitRepositoryReader();
        var unborn = await reader.ReadAsync(temp.Root, TestContext.Current.CancellationToken);
        Assert.Null(unborn.Head);
        await Git("commit", "--allow-empty", "-m", "first");
        await Git("branch", "feature/test");
        await Git("update-ref", "refs/remotes/origin/main", "HEAD");
        await Git("symbolic-ref", "refs/remotes/origin/HEAD", "refs/remotes/origin/main");
        await Git("update-ref", "refs/remotes/upstream/main", "HEAD");
        await Git("tag", "lightweight");
        await Git("tag", "-a", "annotated", "-m", "Test milestone");
        var snapshot = await reader.ReadAsync(temp.Root, TestContext.Current.CancellationToken);
        Assert.Equal(2, snapshot.Tags.Length);
        Assert.All(snapshot.Tags, tag => Assert.Equal(snapshot.Head, tag.Tip));
        Assert.True(snapshot.Branches.Single(b => b.Ref == "refs/remotes/origin/main").IsRemoteDefault);
        Assert.Equal("refs/remotes/origin/main", snapshot.Branches.Single(b => b.Ref == "refs/remotes/origin/HEAD").SymbolicTarget);
        var branch = snapshot.Branches.Single(b => b.Name == "feature/test");
        await Git("commit", "--allow-empty", "-m", "second");
        var history = await reader.HistoryAsync(temp.Root, branch.Tip, 100, TestContext.Current.CancellationToken);
        Assert.Equal("first", Assert.Single(history).Subject);
        Assert.Equal("main", (await reader.ReadAsync(temp.Root, TestContext.Current.CancellationToken)).Current);
        await Git("checkout", "--detach");
        Assert.Equal("Detached HEAD", (await reader.ReadAsync(temp.Root, TestContext.Current.CancellationToken)).Current);
    }
    [AvaloniaFact]
    public async Task RefLabelsRemoteGroupsAndHistoryFooterUseRealRelationships()
    {
        var vm = new GitWorkspaceViewModel(Guid.NewGuid(), "Project", "repo", new DecoratedReader(), new FakeNotes());
        await vm.RefreshAsync();
        Assert.Equal(2, vm.RemoteGroups.Length);
        Assert.Single(vm.RemoteGroups.Single(g => g.Name == "origin").Branches);
        Assert.Equal("main", vm.RemoteGroups.Single(g => g.Name == "origin").Branches[0].RemoteName);
        Assert.Contains(vm.History[0].References, r => r.IsTag && r.Name == "v1");
        Assert.Contains(vm.History[0].References, r => r.IsHead);
        Assert.Equal(64, vm.GraphWidth);
        var window = new GitWorkspaceWindow { DataContext = vm };
        window.Show(); window.UpdateLayout();
        try
        {
            var list = window.FindControl<ListBox>("HistoryList")!;
            Assert.False(vm.HistoryItems.Last().IsCommit);
            Assert.DoesNotContain(list.GetRealizedContainers(), c => c.DataContext is HistoryDisplayItem { IsCommit: false });
            var cells = window.GetVisualDescendants().OfType<VSCodeCompanion.App.Controls.GitGraphCell>().Where(c => c.IsVisible).ToArray();
            Assert.NotEmpty(cells);
            Assert.All(cells, c => Assert.Equal(64, c.Bounds.Width));
            list.ScrollIntoView(vm.HistoryItems.Last()); window.UpdateLayout();
            Assert.Contains(list.GetRealizedContainers(), c => c.DataContext is HistoryDisplayItem { IsCommit: false });
            await vm.NavigateParentCommand.ExecuteAsync("c1");
            Assert.Equal("c1", vm.SelectedCommit!.Commit.Id);
            vm.NewTaskText = "Keep identity"; vm.AddTaskCommand.Execute(null);
            var task = Assert.Single(vm.ActiveTasks);
            task.Done = true;
            Assert.Empty(vm.ActiveTasks); Assert.Same(task, Assert.Single(vm.CompletedTasks));
            Assert.Equal(100, vm.TaskProgress);
        }
        finally { await vm.CloseAsync(); window.Close(); }
    }
    [AvaloniaFact]
    public async Task ScratchpadPopoutPreservesEditorAndStaysOpenWhenSaveFails()
    {
        var store = new FakeNotes();
        var vm = new GitWorkspaceViewModel(Guid.NewGuid(), "Project", "repo", new FakeReader(), store);
        await vm.RefreshAsync();
        var popout = new ScratchpadWindow(vm);
        popout.Show();
        vm.Scratchpad = "Unsaved review";
        store.Fail = true;
        popout.Close();
        Assert.True(popout.IsVisible);
        Assert.Equal("Unsaved review", vm.Scratchpad);
        store.Fail = false;
        popout.Close();
        Assert.False(popout.IsVisible);
        Assert.Equal("Unsaved review", store.Saved!.Scratchpad);
        Assert.True(vm.CanEditNotes);
        await vm.CloseAsync();
    }
    private sealed class DecoratedReader : IGitRepositoryReader
    {
        public Task<RepositorySnapshot> ReadAsync(string path, CancellationToken token) => Task.FromResult(new RepositorySnapshot(
            [new("refs/heads/main", "c0", true), new("refs/remotes/origin/main", "c0", false) { IsRemoteDefault = true },
             new("refs/remotes/origin/HEAD", "c0", false, "refs/remotes/origin/main"), new("refs/remotes/upstream/main", "c1", false)], "main", "c0")
            { Tags = [new("refs/tags/v1", "c0")] });
        public Task<HistoryCommit[]> HistoryAsync(string path, string tip, int count, CancellationToken token) => Task.FromResult(
            Enumerable.Range(0, 60).Select(i => new HistoryCommit("c" + i, i == 0 ? ["c1", "c2"] : i == 59 ? [] : ["c" + (i + 1)], "Commit " + i, "Author", "2026-12-03T20:55:00-08:00")).ToArray());
    }
    private sealed class FakeReader : IGitRepositoryReader
    {
        public Task<RepositorySnapshot> ReadAsync(string path, CancellationToken token) => Task.FromResult(new RepositorySnapshot([new("refs/heads/main", "a", true), new("refs/heads/other", "b", false)], "main", "a"));
        public Task<HistoryCommit[]> HistoryAsync(string path, string tip, int count, CancellationToken token) => Task.FromResult<HistoryCommit[]>([new(tip, [], "Commit", "Author", "date")]);
    }
    private sealed class FakeNotes : IBranchNotesStore
    {
        public bool Fail;
        public BranchNotes? Saved;
        public Task<BranchNotes> LoadAsync(Guid project, string branch) => Task.FromResult(new BranchNotes("", []));
        public Task SaveAsync(Guid project, string branch, BranchNotes notes)
        { if (Fail) throw new IOException("Write blocked"); Saved = notes; return Task.CompletedTask; }
    }
}
