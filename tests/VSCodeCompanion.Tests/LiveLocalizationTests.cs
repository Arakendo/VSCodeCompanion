using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Threading;
using VSCodeCompanion.App.Localization;
using VSCodeCompanion.App.ViewModels;
using VSCodeCompanion.App.Views;
using VSCodeCompanion.Core;
using Xunit;

namespace VSCodeCompanion.Tests;

[CollectionDefinition("Live localization", DisableParallelization = true)]
public class LiveLocalizationCollection { }

[Collection("Live localization")]
public class LiveLocalizationTests
{
    [AvaloniaFact]
    public async Task SwitchingUpdatesExistingWindowAndPreservesSelectionAndInput()
    {
        var previous = Loc.ActiveCulture;
        MainWindow? window = null;
        GitCompareWindow? comparison = null;
        try
        {
            Loc.Configure("en");
            var vm = new MainWindowViewModel(new ProjectLibraryService(MemoryStore.Samples(), new FixedDiscovery(new([], [], false))), new FakeLauncher(), new GitStatusService(new FakeGitReader()));
            await vm.InitializeAsync(scan: false);
            vm.SearchText = "Ferrite";
            var selected = vm.SelectedProject;
            window = new MainWindow(vm);
            comparison = new GitCompareWindow();
            window.Show(); comparison.Show();
            var header = window.FindControl<TextBlock>("NameColumnHeader")!;
            var english = header.Text;
            var title = comparison.Title;
            var task = new BranchTaskViewModel { Text = "Keep this task" };
            var taskNotifications = 0;
            task.PropertyChanged += (_, _) => taskNotifications++;
            Loc.Configure("ar");
            Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
            Assert.NotEqual(english, header.Text);
            Assert.NotEqual(title, comparison.Title);
            Assert.Equal(FlowDirection.RightToLeft, header.FlowDirection);
            Assert.Equal(FlowDirection.LeftToRight, window.FlowDirection);
            Assert.Same(selected, vm.SelectedProject);
            Assert.Equal("Ferrite", vm.SearchText);
            Assert.Equal("Keep this task", task.Text);
            Assert.Equal(0, taskNotifications);
            Loc.Configure("en");
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(english, header.Text);
            Assert.Equal(title, comparison.Title);
            Assert.Equal(FlowDirection.LeftToRight, header.FlowDirection);
        }
        finally { comparison?.Close(); window?.Close(); Loc.RestoreCulture(previous); }
    }
}
