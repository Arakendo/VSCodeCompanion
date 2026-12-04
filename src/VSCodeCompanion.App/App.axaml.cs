using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Styling;
using Microsoft.Extensions.DependencyInjection;
using VSCodeCompanion.Core;
using VSCodeCompanion.Infrastructure;
using VSCodeCompanion.App.ViewModels;
using VSCodeCompanion.App.Views;
using VSCodeCompanion.App.Localization;

namespace VSCodeCompanion.App;

public partial class App : Application
{
    private ServiceProvider? services;
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            services = new ServiceCollection()
                .AddSingleton<ILibraryStore>(_ => new JsonLibraryStore(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "VSCodeCompanion")))
                .AddSingleton<IProjectDiscovery, ProjectDiscoveryService>()
                .AddSingleton<ProjectLibraryService>()
                .AddSingleton<IGitStatusReader>(_ => new GitStatusReader())
                .AddSingleton<GitStatusService>()
                .AddSingleton<IGitOverviewReader, GitOverviewReader>()
                .AddSingleton<IGitRepositoryReader, GitRepositoryReader>()
                .AddSingleton<IGitFilesReader, GitFilesReader>()
                .AddSingleton<INotesPublicationService, NotesPublicationService>()
                .AddSingleton<IBranchNotesStore>(_ => new BranchNotesStore(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "VSCodeCompanion", "branch-notes")))
                .AddSingleton<IToolLocator, WindowsToolLocator>()
                .AddSingleton<IProcessStarter, ProcessStarter>()
                .AddSingleton<IProjectLauncher, WindowsProjectLauncher>()
                .AddSingleton(_ => new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, AutomaticDecompression = System.Net.DecompressionMethods.All }) { Timeout = TimeSpan.FromSeconds(25) })
                .AddSingleton<IDependencyHealthReader, NuGetHealthReader>()
                .AddSingleton<MainWindowViewModel>()
                .AddTransient<MainWindow>()
                .BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
            // Read once before constructing localized views; no UI synchronization context
            // is captured by the background startup load. Discovery remains asynchronous.
            var library = services.GetRequiredService<ProjectLibraryService>();
            Task.Run(() => library.InitializeAsync()).GetAwaiter().GetResult();
            Loc.Configure(library.State.UiLanguage);
            var vm = services.GetRequiredService<MainWindowViewModel>();
            vm.PropertyChanged += (_, args) =>
            {
                if (args.PropertyName == nameof(vm.Notice) && vm.HasNotice)
                    Program.Log.Write("notice", vm.Notice);
                if (args.PropertyName == nameof(vm.SelectedLanguage))
                    Loc.Configure(vm.SelectedLanguage?.Code);
                if (args.PropertyName == nameof(vm.SelectedTheme))
                    RequestedThemeVariant = vm.SelectedTheme switch
                    {
                        "Light" => ThemeVariant.Light,
                        "System" => ThemeVariant.Default,
                        _ => ThemeVariant.Dark
                    };
            };
            desktop.MainWindow = services.GetRequiredService<MainWindow>();
            desktop.MainWindow.Opened += async (_, _) => await vm.InitializeAsync(loadLibrary: false);
            desktop.MainWindow.Activated += async (_, _) => await vm.RefreshGitAsync();
            var readyToClose = false;
            var closing = false;
            desktop.MainWindow.Closing += async (_, args) =>
            {
                if (readyToClose) return;
                args.Cancel = true;
                if (closing) return;
                closing = true;
                if (desktop.MainWindow is MainWindow main && !await main.SaveWorkspaceNotesAsync())
                { closing = false; return; }
                await vm.ShutdownAsync();
                readyToClose = true;
                desktop.MainWindow.Close();
            };
            desktop.Exit += (_, _) => services.Dispose();
        }
        base.OnFrameworkInitializationCompleted();
    }
}

