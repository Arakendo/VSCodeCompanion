using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using VSCodeCompanion.App.Views;
using VSCodeCompanion.Core;
using VSCodeCompanion.Infrastructure;
using VSCodeCompanion.App.ViewModels;
using Xunit;
namespace VSCodeCompanion.Tests;
public class FavoriteOrderTests
{
    [AvaloniaFact]
    public async Task PointerDragMovesFavoriteBeforeTarget()
    {
        var store = MemoryStore.Samples();
        store.State = store.State with { Projects = store.State.Projects.Select(p => p with { IsFavorite = true }).ToArray() };
        var service = new ProjectLibraryService(store, new FixedDiscovery(new([], [], false)));
        var vm = new MainWindowViewModel(service, new FakeLauncher(), new(new FakeGitReader()));
        await vm.InitializeAsync(false); vm.ShowFavoritesCommand.Execute(null);
        var window = new MainWindow(vm); window.Show(); window.UpdateLayout();
        try
        {
            var list = window.FindControl<ListBox>("ProjectList")!;
            var first = list.ContainerFromIndex(0)!; var last = list.ContainerFromIndex(2)!;
            var id = vm.Projects[2].Entry.Id;
            var start = last.TranslatePoint(new Point(30, 20), window)!.Value;
            var end = first.TranslatePoint(new Point(30, 5), window)!.Value;
            window.MouseDown(start, MouseButton.Left);
            window.MouseMove(end, RawInputModifiers.LeftMouseButton);
            window.MouseUp(end, MouseButton.Left);
            Assert.Equal(id, service.FavoriteIds()[0]);
        }
        finally { window.Close(); }
    }
    [Fact]
    public async Task OrderSurvivesReloadAndNewFavoritesAppend()
    {
        using var temp = new TestDirectory();
        var store = new JsonLibraryStore(temp.Root);
        await store.LoadAsync();
        var a = Guid.NewGuid(); var b = Guid.NewGuid(); var c = Guid.NewGuid();
        await store.SaveAsync(new() { Projects = [new(a, @"K:\Source\Alpha", IsFavorite: true), new(b, @"K:\Source\Beta", IsFavorite: true), new(c, @"K:\Source\Aardvark")] });
        var service = new ProjectLibraryService(store, new FixedDiscovery(new([], [], false)));
        await service.InitializeAsync();
        Assert.Equal(new[] { a, b }, service.FavoriteIds());
        await service.MoveFavoriteAsync(b, a, false);
        await service.SetFavoriteAsync(c, true);
        var restored = new ProjectLibraryService(new JsonLibraryStore(temp.Root), new FixedDiscovery(new([], [], false)));
        await restored.InitializeAsync();
        Assert.Equal(new[] { b, a, c }, restored.FavoriteIds());
        await restored.SetFavoriteAsync(a, false);
        await restored.SetFavoriteAsync(a, true);
        Assert.Equal(new[] { b, c, a }, restored.FavoriteIds());
    }
    [Fact]
    public async Task ReorderWriteFailureLeavesExistingOrderIntact()
    {
        var store = MemoryStore.Samples();
        store.State = store.State with { Projects = store.State.Projects.Select(p => p with { IsFavorite = true }).ToArray() };
        var service = new ProjectLibraryService(store, new FixedDiscovery(new([], [], false)));
        await service.InitializeAsync(); var original = service.FavoriteIds();
        store.FailWrites = true;
        await Assert.ThrowsAsync<IOException>(() => service.MoveFavoriteAsync(original[2], original[0], false));
        Assert.Equal(original, service.FavoriteIds());
    }
    [Fact]
    public async Task FilteredReorderPreservesHiddenFavoritesAndAllProjectsSort()
    {
        var store = MemoryStore.Samples();
        store.State = store.State with { Projects = store.State.Projects.Select(p => p with { IsFavorite = true }).ToArray() };
        var service = new ProjectLibraryService(store, new FixedDiscovery(new([], [], false)));
        var vm = new MainWindowViewModel(service, new FakeLauncher(), new(new FakeGitReader()));
        await vm.InitializeAsync(false); vm.ShowFavoritesCommand.Execute(null);
        var original = service.FavoriteIds();
        vm.TechnologyFilter = "Rust";
        Assert.Equal(2, vm.Projects.Count);
        var first = vm.Projects[0].Entry.Id; var last = vm.Projects[1].Entry.Id;
        await vm.MoveFavoriteAsync(last, first, false);
        Assert.Equal(last, vm.Projects[0].Entry.Id);
        Assert.Equal(original.Order(), service.FavoriteIds().Order());
        vm.TechnologyFilter = "All technologies"; vm.ShowAllProjectsCommand.Execute(null);
        Assert.Equal(vm.Projects.Select(p => p.Name).Order(StringComparer.OrdinalIgnoreCase), vm.Projects.Select(p => p.Name));
    }
}
