using System.Globalization;
using System.Resources;
using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.VisualTree;
using VSCodeCompanion.App.Localization;
using VSCodeCompanion.App.ViewModels;
using VSCodeCompanion.App.Views;
using VSCodeCompanion.Core;
using VSCodeCompanion.Infrastructure;
using Xunit;

namespace VSCodeCompanion.Tests;

public class LocalizationTests
{
#if DEBUG
    [AvaloniaFact]
    public async Task PseudoLocaleExercisesRealBindingsAtMinimumWindowWidth()
    {
        var previous = CultureInfo.CurrentUICulture;
        MainWindow? window = null;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("qps-ploc");
            var vm = new MainWindowViewModel(new ProjectLibraryService(MemoryStore.Samples(), new FixedDiscovery(new([], [], false))), new FakeLauncher(), new GitStatusService(new FakeGitReader()));
            await vm.InitializeAsync(scan: false);
            window = new MainWindow(vm) { Width = 920, Height = 600 };
            window.Show(); window.UpdateLayout();
            var name = window.FindControl<TextBlock>("NameColumnHeader")!;
            var technology = window.FindControl<TextBlock>("TechnologyColumnHeader")!;
            Assert.StartsWith("[!", name.Text);
            Assert.True(name.Bounds.Right < technology.Bounds.Left);
            Assert.Equal(FlowDirection.LeftToRight, window.FlowDirection);
            Assert.Equal("All Git states", vm.GitFilter);
            Assert.Equal(@"K:\Source\Ferrite", vm.Projects.Single(p => p.Name == "Ferrite").DirectoryPath);
        }
        finally { window?.Close(); CultureInfo.CurrentUICulture = previous; }
    }
#endif
    [Fact]
    public void PseudoLocalizationPreservesFormatTokensAndDoesNotTransformArguments()
    {
        var manager = new ResourceManager("VSCodeCompanion.App.Localization.Strings", typeof(Loc).Assembly);
        foreach (System.Collections.DictionaryEntry entry in manager.GetResourceSet(CultureInfo.InvariantCulture, true, false)!)
        {
            var source = (string)entry.Value!;
            var expanded = PseudoLocalization.Expand(source);
            Assert.StartsWith("[!", expanded);
            Assert.True(expanded.Length > source.Length);
            Assert.Equal(System.Text.RegularExpressions.Regex.Matches(source, @"\{\d+(?::[^}]+)?\}").Select(m => m.Value),
                System.Text.RegularExpressions.Regex.Matches(expanded, @"\{\d+(?::[^}]+)?\}").Select(m => m.Value));
        }
        const string path = @"K:\Source\Sample";
        Assert.Contains(path, string.Format(PseudoLocalization.Expand("Open {0}"), path));
        Assert.Contains("2026", string.Format(PseudoLocalization.Expand("Checked {0:yyyy}"), new DateTime(2026, 12, 3)));
    }
    [Fact]
    public async Task ArabicProgressAndValidationDoNotChangeStoredSettingsOrDiagnostics()
    {
        var previous = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("ar");
            var store = MemoryStore.Samples();
            var vm = new MainWindowViewModel(new ProjectLibraryService(store, new FixedDiscovery(new([], [], false))), new FakeLauncher(), new GitStatusService(new FakeGitReader()));
            await vm.InitializeAsync(scan: false);
            var before = JsonSerializer.Serialize(store.State);
            vm.DepthText = "11";
            await vm.SaveSettingsCommand.ExecuteAsync(null);
            Assert.Equal("يجب أن يكون عمق الاكتشاف بين 0 و10.", vm.Notice);
            Assert.Equal(before, JsonSerializer.Serialize(store.State));
            vm.DepthText = "invalid";
            await vm.SaveSettingsCommand.ExecuteAsync(null);
            Assert.Equal("يجب أن يكون عمق الاكتشاف عددًا صحيحًا.", vm.Notice);
            Assert.Equal(before, JsonSerializer.Serialize(store.State));
            await vm.RefreshGitAsync(force: true);
            Assert.Equal("تم تحديث حالة Git", vm.GitProgress);
            await vm.CheckAllProjectsCommand.ExecuteAsync(null);
            Assert.Contains("المشاريع المفحوصة", vm.CheckProgress);
            Assert.Contains("3/3", vm.CheckProgress);
            Assert.All(store.Cache, p => Assert.Contains("Dependency checks not supported for this project's technologies.", p.Dependencies!.Warnings));
            await vm.ShutdownAsync();
        }
        finally { CultureInfo.CurrentUICulture = previous; }
    }
    [Fact]
    public async Task ArabicFilePreviewFailureClearsLoadingAndPreservesSuccessfulSourceText()
    {
        var previous = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("ar");
            var reader = new PreviewReader();
            var vm = new GitFilesViewModel("repo", new("abc", [], "subject", "author", "date"), reader);
            await vm.InitializeAsync();
            vm.SelectedEntry = vm.Entries.Single();
            await vm.OpenCommand.ExecuteAsync(null);
            Assert.Contains("المعاينة غير متاحة", vm.Preview);
            Assert.DoesNotContain("جارٍ التحميل", vm.Preview);
            reader.Fail = false;
            await vm.OpenCommand.ExecuteAsync(null);
            Assert.Equal("Loading is source text, not application state", vm.Preview);
            Assert.Equal("/source.txt", vm.PreviewTitle);
            Assert.Contains("متقدم: 2", GitLabels.Sync(new(GitAvailability.Available, Upstream: "origin/main", Ahead: 2, Behind: 1)));
            Assert.Contains("origin/main", GitLabels.Sync(new(GitAvailability.Available, Upstream: "origin/main", Ahead: 2, Behind: 1)));
            var change = new GitChange("src/file.cs", null, "A", "M", false, false);
            Assert.Contains("مضاف", GitLabels.Change(change));
            Assert.Equal("A", change.IndexStatus);
            vm.Cancel();
        }
        finally { CultureInfo.CurrentUICulture = previous; }
    }

    private sealed class PreviewReader : IGitFilesReader
    {
        public bool Fail = true;
        public Task<GitTreeEntry[]> TreeAsync(string repository, string objectId, CancellationToken token) =>
            Task.FromResult<GitTreeEntry[]>([new("source.txt", "abc", "blob", "100644")]);
        public Task<string> PreviewAsync(string repository, GitTreeEntry entry, CancellationToken token) =>
            Fail ? Task.FromException<string>(new IOException("Read failed")) : Task.FromResult("Loading is source text, not application state");
        public Task<string> PatchAsync(string repository, HistoryCommit commit, CancellationToken token) => Task.FromResult("");
    }
    [AvaloniaFact]
    public async Task ArabicWorkspaceSavesOriginalNotesAndDependencyPresentationPreservesReport()
    {
        var previous = CultureInfo.CurrentUICulture;
        using var directory = new TestDirectory();
        var notes = new BranchNotesStore(directory.Root);
        var id = Guid.NewGuid();
        GitWorkspaceWindow? window = null;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("ar");
            var vm = new GitWorkspaceViewModel(id, "Project", directory.Root, new LocalizedRepository(), notes);
            await vm.RefreshAsync();
            window = new GitWorkspaceWindow { DataContext = vm };
            window.Show(); window.UpdateLayout();
            Assert.Equal(FlowDirection.LeftToRight, window.FlowDirection);
            Assert.Equal("feature/notes", vm.InspectedBranch);
            Assert.Contains("الفروع المحلية", vm.BranchSummary);
            vm.Scratchpad = "ملاحظات مع path/src.cs";
            Assert.True(await vm.SaveAsync());
            Assert.Equal(vm.Scratchpad, (await notes.LoadAsync(id, "refs/heads/feature/notes")).Scratchpad);
            Assert.Equal("تم الحفظ محليًا", vm.NotesStatus);
            Assert.True(await vm.CloseAsync());

            var report = new DependencyReport(DateTimeOffset.UtcNow,
                [new("Package.Example", "1.0", true, "src/app.csproj", "2.0", [new("High", "https://example.com/advisory")])], []);
            var original = JsonSerializer.Serialize(report);
            var converter = new DependencyLabelConverter();
            Assert.Contains("الثغرات", DependencyLabels.Summary(report));
            Assert.Equal("عالية", converter.Convert("High", typeof(string), "Severity", CultureInfo.CurrentCulture));
            Assert.Equal("VendorSpecific", converter.Convert("VendorSpecific", typeof(string), "Severity", CultureInfo.CurrentCulture));
            Assert.Equal("مباشرة", converter.Convert(true, typeof(string), "Relation", CultureInfo.CurrentCulture));
            Assert.Equal(original, JsonSerializer.Serialize(report));
        }
        finally { window?.Close(); CultureInfo.CurrentUICulture = previous; }
    }

    private sealed class LocalizedRepository : IGitRepositoryReader
    {
        public Task<RepositorySnapshot> ReadAsync(string path, CancellationToken token) => Task.FromResult(
            new RepositorySnapshot([new("refs/heads/feature/notes", "abc", true)], "feature/notes", "abc"));
        public Task<HistoryCommit[]> HistoryAsync(string path, string tip, int count, CancellationToken token) =>
            Task.FromResult<HistoryCommit[]>([new("abc", [], "Original subject", "Author", "2026-12-03T12:00:00Z")]);
    }
    [Theory]
    [InlineData("system", "ar-SA", "ar")]
    [InlineData("system", "fr-CA", "en")]
    [InlineData("en", "ar-EG", "en")]
    [InlineData("ar", "en-US", "ar")]
    [InlineData("unsupported", "en-US", "en")]
    public void LanguagePreferenceResolvesSupportedFallback(string preference, string system, string expected) =>
        Assert.Equal(expected, Loc.ResolveLanguage(preference, CultureInfo.GetCultureInfo(system)));

    [Fact]
    public void ArabicResourcesArePackagedAndMatchEnglishKeysAndPlaceholders()
    {
        var manager = new ResourceManager("VSCodeCompanion.App.Localization.Strings", typeof(Loc).Assembly);
        var english = manager.GetResourceSet(CultureInfo.InvariantCulture, true, false)!;
        var arabic = manager.GetResourceSet(CultureInfo.GetCultureInfo("ar"), true, false)!;
        Assert.NotNull(arabic);
        var count = 0;
        foreach (System.Collections.DictionaryEntry entry in english)
        {
            var translation = arabic.GetString((string)entry.Key);
            Assert.False(string.IsNullOrWhiteSpace(translation), (string)entry.Key);
            Assert.Equal(System.Text.RegularExpressions.Regex.Matches((string)entry.Value!, @"\{\d+(?::[^}]+)?\}").Select(m => m.Value).Order(),
                System.Text.RegularExpressions.Regex.Matches(translation!, @"\{\d+(?::[^}]+)?\}").Select(m => m.Value).Order());
            count++;
        }
        Assert.True(count > 70);
        Assert.Equal("الإعدادات", manager.GetString("Main.Settings", CultureInfo.GetCultureInfo("ar-SA")));
        Assert.Equal("Settings", manager.GetString("Main.Settings", CultureInfo.GetCultureInfo("fr")));
    }

    [Fact]
    public async Task LanguageSurvivesJsonReloadAndFailedSaveDoesNotPublishIt()
    {
        using var directory = new TestDirectory();
        var store = new JsonLibraryStore(directory.Root);
        var library = new ProjectLibraryService(store, new FixedDiscovery(new([], [], false)));
        await library.InitializeAsync();
        await library.ConfigureAsync([], [], 3, "Dark", uiLanguage: "ar");
        Assert.Equal("ar", (await new JsonLibraryStore(directory.Root).LoadAsync()).State.UiLanguage);
        Assert.Equal("system", JsonSerializer.Deserialize<LibraryState>("{}")!.UiLanguage);
        await Assert.ThrowsAsync<ArgumentException>(() => library.ConfigureAsync([], [], 3, "Dark", uiLanguage: "xx"));
        Assert.Equal("ar", library.State.UiLanguage);
        var memory = new MemoryStore();
        library = new(memory, new FixedDiscovery(new([], [], false)));
        await library.InitializeAsync();
        memory.FailWrites = true;
        await Assert.ThrowsAsync<IOException>(() => library.ConfigureAsync([], [], 3, "Dark", uiLanguage: "ar"));
        Assert.Equal("system", library.State.UiLanguage);
    }

    [AvaloniaFact]
    public async Task ArabicProjectWindowsLocalizePresentationWithoutTranslatingProjectData()
    {
        var prior = CultureInfo.CurrentUICulture;
        var windows = new List<Window>();
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("ar");
            var vm = new MainWindowViewModel(new ProjectLibraryService(MemoryStore.Samples(), new FixedDiscovery(new([], [], false))), new FakeLauncher(), new GitStatusService(new FakeGitReader()));
            await vm.InitializeAsync(scan: false);
            var project = vm.SelectedProject!;
            project.Git = new(GitAvailability.Available, Branch: "feature/notes", HasCommits: true, HasTrackedChanges: true, ModifiedCount: 3);
            Assert.Equal("feature/notes", project.Branch);
            Assert.Equal(project.Entry.DirectoryPath, project.DirectoryPath);
            Assert.Contains("معدّل", project.GitSummary);
            Assert.Contains("3", project.GitCompactSummary);
            vm.GitFilter = "Modified";
            Assert.Contains(project, vm.Projects);
            using var manage = new ManageProjectViewModel(vm, project);
            windows.Add(new ComponentsWindow { DataContext = project });
            windows.Add(new ManageProjectWindow(manage));
            windows.Add(new LogsWindow { DataContext = vm });
            foreach (var window in windows)
            {
                window.Show();
                window.UpdateLayout();
                Assert.Equal(FlowDirection.LeftToRight, window.FlowDirection);
                Assert.Contains(window.Title!, c => c >= '\u0600' && c <= '\u06ff');
            }
            Assert.Contains(windows[1].GetVisualDescendants().OfType<TextBlock>(), t => t.Text == "اسم العرض" && t.FlowDirection == FlowDirection.RightToLeft);
            Assert.Equal("feature/notes", project.Branch);
        }
        finally
        {
            foreach (var window in windows) window.Close();
            CultureInfo.CurrentUICulture = prior;
        }
    }

    [AvaloniaFact]
    public async Task ArabicKeepsPaneGeometryAndPersistsPreferenceWithoutChangingFilterKeys()
    {
        var prior = CultureInfo.CurrentUICulture;
        try
        {
            async Task<(MainWindow, MainWindowViewModel, MemoryStore)> Create(string culture)
            {
                CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(culture);
                var store = MemoryStore.Samples();
                var vm = new MainWindowViewModel(new ProjectLibraryService(store, new FixedDiscovery(new([], [], false))), new FakeLauncher(), new GitStatusService(new FakeGitReader()));
                await vm.InitializeAsync(scan: false);
                var window = new MainWindow(vm);
                window.Show();
                window.UpdateLayout();
                return (window, vm, store);
            }
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("en");
            var (english, _, _) = await Create("en");
            var englishBounds = english.FindControl<ListBox>("ProjectList")!.Bounds;
            english.Close();
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("ar");
            var (arabic, vm, store) = await Create("ar");
            try
            {
                Assert.Equal(FlowDirection.LeftToRight, arabic.FlowDirection);
                Assert.Equal(englishBounds, arabic.FindControl<ListBox>("ProjectList")!.Bounds);
                var nameHeader = arabic.FindControl<TextBlock>("NameColumnHeader")!;
                var technologyHeader = arabic.FindControl<TextBlock>("TechnologyColumnHeader")!;
                Assert.Equal(Avalonia.Layout.HorizontalAlignment.Left, nameHeader.HorizontalAlignment);
                Assert.True(nameHeader.Bounds.Right + 20 < technologyHeader.Bounds.Left);
                Assert.Equal("كل المشاريع", vm.LibraryTitle);
                Assert.Contains(arabic.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == "المكتبة" && t.FlowDirection == FlowDirection.RightToLeft);
                Assert.Equal("All Git states", vm.GitFilter);
                Assert.Equal("Dark", vm.SelectedTheme);
                vm.SelectedLanguage = vm.Languages.Single(l => l.Code == "ar");
                await vm.SaveSettingsCommand.ExecuteAsync(null);
                Assert.Equal("ar", store.State.UiLanguage);
                Assert.Equal("Dark", store.State.Theme);
            }
            finally { arabic.Close(); }
        }
        finally { CultureInfo.CurrentUICulture = prior; }
    }
}
