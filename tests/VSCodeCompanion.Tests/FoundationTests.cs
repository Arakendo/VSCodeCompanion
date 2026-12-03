using Avalonia;
using Avalonia.Controls;
using Avalonia.Automation;
using Avalonia.VisualTree;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;

using VSCodeCompanion.App.ViewModels;
using VSCodeCompanion.App.Views;
using VSCodeCompanion.Core;
using Xunit;

[assembly: AvaloniaTestApplication(typeof(VSCodeCompanion.Tests.TestApp))]
namespace VSCodeCompanion.Tests;

public static class TestApp
{
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<VSCodeCompanion.App.App>().UseHeadless(new AvaloniaHeadlessPlatformOptions());
}

public class FoundationTests
{
    [AvaloniaFact]
    public async Task ManagementWindowEditsItsOriginalProjectAfterSelectionChanges()
    {
        var vm = await CreateViewModelAsync();
        var original = vm.SelectedProject!;
        var other = vm.Projects.First(p => p.Entry.Id != original.Entry.Id);
        using var editor = new ManageProjectViewModel(vm, original);
        vm.SelectedProject = other;
        editor.DisplayName = "Renamed original";
        await editor.SaveCommand.ExecuteAsync(null);
        Assert.Equal("Renamed original", vm.FindProject(original.Entry.Id)!.Name);
        Assert.Equal(other.Name, vm.FindProject(other.Entry.Id)!.Name);
        await editor.RemoveCommand.ExecuteAsync(null);
        Assert.Null(vm.FindProject(original.Entry.Id));
        Assert.NotNull(vm.FindProject(other.Entry.Id));
    }
    private static async Task<MainWindowViewModel> CreateViewModelAsync()
    {
        var vm = new MainWindowViewModel(new ProjectLibraryService(MemoryStore.Samples(), new FixedDiscovery(new([], [], false))), new FakeLauncher(), new GitStatusService(new FakeGitReader()));
        await vm.InitializeAsync(scan: false);
        return vm;
    }
    [Theory]
    [InlineData("rust", 2)]
    [InlineData("K:\\Source\\Hangar", 1)]
    [InlineData("  TOSUMU  ", 1)]
    [InlineData("not-present", 0)]
    public async Task SearchMatchesNamesPathsAndTechnology(string query, int expected)
    {
        var vm = await CreateViewModelAsync();
        vm.SearchText = query;
        Assert.Equal(expected, vm.Projects.Count);
        Assert.Equal(expected == 0, vm.HasNoResults);
        Assert.Equal(expected != 0, vm.HasSelection);
    }

    [Fact]
    public async Task RemovingCurrentFavoriteReconcilesSelection()
    {
        var vm = await CreateViewModelAsync();
        vm.ShowFavoritesCommand.Execute(null);
        Assert.Single(vm.Projects);
        await vm.ToggleFavoriteCommand.ExecuteAsync(null);
        Assert.Empty(vm.Projects);
        Assert.Null(vm.SelectedProject);
        vm.ShowAllProjectsCommand.Execute(null);
        Assert.Equal(3, vm.Projects.Count);
        Assert.NotNull(vm.SelectedProject);
    }

    [Fact]
    public void GitStatesCanCoexist()
    {
        var entry = new SampleProjects().Entries[0] with
        {
            Git = new(GitAvailability.Available, IsDetached: true, HasTrackedChanges: true, HasUntrackedFiles: true)
        };
        var vm = new ProjectViewModel(entry);
        Assert.Equal("Detached HEAD · Modified · Untracked files", vm.GitSummary);
    }

    [AvaloniaFact]
    public async Task WindowLoadsAndSearchBindingUpdatesSelection()
    {
        var vm = await CreateViewModelAsync();
        var window = new MainWindow(vm);
        try
        {
            window.Show();
            var search = window.FindControl<TextBox>("SearchBox")!;
            search.Text = "Hangar";
            Assert.Single(vm.Projects);
            Assert.Equal("Hangar", vm.SelectedProject?.Name);
            window.UpdateLayout();
            var list = window.GetVisualDescendants().OfType<ListBox>().Single();
            Assert.Equal("Hangar", AutomationProperties.GetName(list.ContainerFromIndex(0)!));
            search.Text = "nothing";
            Assert.Null(vm.SelectedProject);
        }
        finally { window.Close(); }
    }
}



