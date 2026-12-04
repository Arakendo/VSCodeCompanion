using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using VSCodeCompanion.Core;
using VSCodeCompanion.App.Localization;

namespace VSCodeCompanion.App.ViewModels;

public partial class MainWindowViewModel(ProjectLibraryService library, IProjectLauncher launcher, GitStatusService gitService, IDependencyHealthReader? dependencyReader = null) : LocalizedViewModel
{
    private List<ProjectViewModel> allProjects = [];
    public ProjectViewModel? FindProject(Guid id) => allProjects.FirstOrDefault(p => p.Entry.Id == id);
    public async Task<bool> RenameProjectByIdAsync(Guid id, string name)
    {
        var saved = false;
        await RunAsync(async () =>
        {
            if (!CanWrite) return;
            await library.RenameAsync(id, name);
            ReplaceEntries(library.Entries());
            StatusMessage = Loc.Get("Project.NameSaved");
            saved = true;
        });
        return saved;
    }
    public async Task<bool> RemoveProjectByIdAsync(Guid id)
    {
        var removed = false;
        await RunAsync(async () =>
        {
            if (!CanWrite) return;
            await library.RemoveAsync(id);
            SyncSettings();
            ReplaceEntries(library.Entries());
            StatusMessage = Loc.Get("Project.Removed");
            removed = true;
        });
        return removed;
    }
    private readonly Dictionary<string, DependencyReport> dependencyReports = new(ProjectPaths.Comparer);
    public async Task SetDependencyReportAsync(string path, DependencyReport report)
    {
        await library.SaveDependencyReportAsync(path, report);
        dependencyReports[path] = report;
        foreach (var project in allProjects.Where(p => ProjectPaths.Comparer.Equals(p.DirectoryPath, path))) project.Dependencies = report;
    }
    [ObservableProperty] private bool isCheckingProjects;
    [ObservableProperty] private string checkProgress = "";
    private CancellationTokenSource? checkCancellation;
    [RelayCommand] private void CancelProjectChecks() => checkCancellation?.Cancel();
    [RelayCommand] private Task CheckSelectedProjectAsync() => CheckProjectsAsync(SelectedProject is { } p ? [p.Entry.Id] : []);
    [RelayCommand] private Task CheckAllProjectsAsync() => CheckProjectsAsync(allProjects.Select(p => p.Entry.Id).ToArray());
    private Task CheckProjectsAsync(Guid[] ids) => RunAsync(async () =>
    {
        if (!CanWrite || ids.Length == 0) return;
        using var cancellation = new CancellationTokenSource();
        checkCancellation = cancellation;
        IsCheckingProjects = true;
        var failed = 0;
        var done = 0;
        try
        {
            foreach (var id in ids)
            {
                cancellation.Token.ThrowIfCancellationRequested();
                var original = FindProject(id);
                if (original is null) continue;
                CheckProgress = Loc.Format("Progress.Checking", done + 1, ids.Length, original.Name);
                try
                {
                    await library.InspectProjectAsync(id, cancellation.Token);
                    ReplaceEntries(library.Entries());
                    var project = FindProject(id)!;
                    if (project.HasFolderIssue) throw new IOException(project.AvailabilityLabel);
                    DependencyReport report;
                    if (!project.HasNuGet)
                        report = new(DateTimeOffset.UtcNow, [], ["Dependency checks not supported for this project's technologies."], Supported: false);
                    else
                    {
                        if (dependencyReader is null) throw new InvalidOperationException(Loc.Get("Validation.DependencyReader"));
                        report = await Task.Run(() => dependencyReader.CheckAsync(project.Entry, cancellation.Token), cancellation.Token);
                        if (project.Technologies.Any(t => t != ".NET"))
                            report = report with { Warnings = [..report.Warnings, "Only NuGet dependencies checked; other technologies are not supported."] };
                    }
                    cancellation.Token.ThrowIfCancellationRequested();
                    await SetDependencyReportAsync(project.DirectoryPath, report);
                }
                catch (OperationCanceledException) when (!cancellation.IsCancellationRequested)
                {
                    failed++;
                    Notice = Loc.Format("Progress.CheckTimeout", original.Name);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or HttpRequestException or System.Text.Json.JsonException or InvalidOperationException or FormatException or KeyNotFoundException or ArgumentException)
                {
                    failed++;
                    Notice = Loc.Format("Progress.CheckFailed", original.Name, ex.Message);
                }
                done++;
            }
            CheckProgress = Loc.Format("Progress.Checked", done, ids.Length) + (failed > 0 ? Loc.Format("Progress.Failures", failed) : "");
        }
        catch (OperationCanceledException) { CheckProgress = Loc.Format("Progress.Cancelled", done, ids.Length); }
        finally { checkCancellation = null; IsCheckingProjects = false; }
    });
    private CancellationTokenSource? scanCancellation;
    private bool initialized;
    private bool shuttingDown;
    private TaskCompletionSource? activeOperation;
    private TaskCompletionSource? activeLaunch;
    [ObservableProperty] private bool isLaunching;
    partial void OnIsLaunchingChanged(bool value) => OnPropertyChanged(nameof(CanLaunch));
    private CancellationTokenSource? gitCancellation;
    private Task gitTask = Task.CompletedTask;
    private int gitGeneration;
    private HashSet<Guid> visibleProjectIds = [];
    [ObservableProperty] private bool isGitRefreshing;
    [ObservableProperty] private string gitProgress = "";
    [ObservableProperty] private string gitFilter = "All Git states";
    public IReadOnlyList<string> GitFilters { get; } = ["All Git states", "Clean", "Modified", "Untracked", "Conflicts", "Detached HEAD", "No commits", "Not a repository", "Unavailable"];

    public void SetVisibleProjects(IEnumerable<Guid> ids) => visibleProjectIds = ids.ToHashSet();
    partial void OnGitFilterChanged(string value) => Refilter();
    [RelayCommand] private Task RefreshGitNowAsync() => RefreshGitAsync(force: true);
    [RelayCommand] private void CancelGit() => gitCancellation?.Cancel();

    public Task RefreshGitAsync(bool force = false)
    {
        if (shuttingDown || !initialized || IsBusy || allProjects.Count == 0 || (IsGitRefreshing && !force)) return Task.CompletedTask;
        gitCancellation?.Cancel();
        var cancellation = new CancellationTokenSource();
        gitCancellation = cancellation;
        var generation = ++gitGeneration;
        var previous = gitTask;
        IsGitRefreshing = true;
        gitTask = RunGitRefreshAsync(previous, cancellation, generation, force);
        return gitTask;
    }

    private async Task RunGitRefreshAsync(Task previous, CancellationTokenSource cancellation, int generation, bool force)
    {
        try
        {
            await previous; // Reap cancelled processes before a replacement batch starts.
            cancellation.Token.ThrowIfCancellationRequested();
            var filtered = Projects.Select(p => p.Entry.Id).ToHashSet();
            var pending = allProjects.Where(p => force || !gitService.IsFresh(p.DirectoryPath))
                .OrderByDescending(p => p.Entry.Id == SelectedProject?.Entry.Id)
                .ThenByDescending(p => visibleProjectIds.Contains(p.Entry.Id))
                .ThenByDescending(p => filtered.Contains(p.Entry.Id))
                .Select(p => (p.Entry.Id, p.DirectoryPath)).ToArray();
            var next = -1;
            var completed = 0;
            GitProgress = pending.Length == 0 ? Loc.Get("Progress.GitCurrent") : Loc.Format("Progress.GitChecking", 0, pending.Length);
            async Task Worker()
            {
                int index;
                while ((index = Interlocked.Increment(ref next)) < pending.Length)
                {
                    cancellation.Token.ThrowIfCancellationRequested();
                    var item = pending[index];
                    ApplyGit(item.Id, item.DirectoryPath, new(GitAvailability.Checking), generation);
                    var status = await gitService.GetAsync(item.DirectoryPath, force, cancellation.Token);
                    ApplyGit(item.Id, item.DirectoryPath, status, generation);
                    var done = Interlocked.Increment(ref completed);
                    if (generation == gitGeneration) GitProgress = Loc.Format("Progress.GitChecking", done, pending.Length);
                }
            }
            await Task.WhenAll(Enumerable.Range(0, Math.Min(4, pending.Length)).Select(_ => Worker()));
            if (generation == gitGeneration) GitProgress = Loc.Get("Progress.GitUpdated");
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
            if (generation == gitGeneration) GitProgress = Loc.Get("Progress.GitCancelled");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            if (generation == gitGeneration) GitProgress = Loc.Format("Progress.GitFailed", ex.Message);
        }
        finally
        {
            if (generation == gitGeneration)
            {
                foreach (var project in allProjects.Where(p => p.Git.Availability == GitAvailability.Checking))
                    project.Git = gitService.Cached(project.DirectoryPath) ?? new(GitAvailability.Unavailable, Error: "Git check did not finish.");
                IsGitRefreshing = false;
                gitCancellation = null;
                if (GitFilter != "All Git states") Refilter();
            }
            cancellation.Dispose();
        }
    }

    private void ApplyGit(Guid id, string path, GitStatus status, int generation)
    {
        if (generation != gitGeneration) return;
        var project = allProjects.FirstOrDefault(p => p.Entry.Id == id && ProjectPaths.Comparer.Equals(p.DirectoryPath, path));
        if (project is null) return;
        project.Git = status;
        if (GitFilter != "All Git states") Refilter();
    }
    public ObservableCollection<ProjectViewModel> Projects { get; } = [];
    public ObservableCollection<string> SourceRoots { get; } = [];
    public ObservableCollection<string> TechnologyOptions { get; } = ["All technologies"];
    [ObservableProperty] private string searchText = "";
    [ObservableProperty] private bool favoritesOnly;
    [ObservableProperty] private bool isSettingsOpen;
    [ObservableProperty] private ProjectViewModel? selectedProject;
    [ObservableProperty] private string selectedTheme = "Dark";
    public IReadOnlyList<LanguageOption> Languages { get; } =
        [new("system", Loc.Get("Language.System")), new("en", "English"), new("ar", "العربية")];
    [ObservableProperty] private LanguageOption? selectedLanguage;
    [ObservableProperty] private string statusMessage = Loc.Get("Library.Loading");
    [ObservableProperty] private string notice = "";
    [ObservableProperty] private bool isBusy;
    [ObservableProperty] private bool canWrite;
    [ObservableProperty] private bool canRecover;
    [ObservableProperty] private string rootsText = "";
    [ObservableProperty] private string exclusionsText = "";
    [ObservableProperty] private string depthText = "3";
    [ObservableProperty] private string displayNameText = "";
    [ObservableProperty] private string technologyFilter = "All technologies";
    [ObservableProperty] private string sortBy = "Name";
    [ObservableProperty] private string editorExecutable = "";
    [ObservableProperty] private string selectedTerminal = "Automatic";

    public IReadOnlyList<string> TerminalOptions { get; } = ["Automatic", "Windows Terminal", "PowerShell"];
    public string EditorActionLabel => string.IsNullOrEmpty(library.State.Launch.EditorExecutable) ? Loc.Get("Action.VSCode") : Loc.Get("Action.Editor");
    public bool CanLaunch => !shuttingDown && CanWrite && !IsLaunching && (!IsBusy || IsScanning) &&
        SelectedProject is { } selected && library.State.Projects.Any(p => p.Id == selected.Entry.Id);

    public IReadOnlyList<string> Themes { get; } = ["Dark", "Light", "System"];
    public IReadOnlyList<string> SortOptions { get; } = ["Name", "Last opened"];
    public string LibraryTitle => Loc.Get(FavoritesOnly ? "Main.Favorites" : "Main.AllProjects");
    public string ResultSummary => Loc.Format("Library.Results", Projects.Count, allProjects.Count);
    public bool HasNoResults => Projects.Count == 0;
    public bool HasSelection => SelectedProject is not null;
    public bool IsLibraryOpen => !IsSettingsOpen;
    public bool IsAllProjectsSelected => !FavoritesOnly && !IsSettingsOpen;
    public bool IsFavoritesSelected => FavoritesOnly && !IsSettingsOpen;
    public bool CanEdit => !shuttingDown && CanWrite && !IsBusy;
    public bool HasNotice => !string.IsNullOrEmpty(Notice);
    public bool IsScanning => scanCancellation is not null && IsBusy;

    public async Task InitializeAsync(bool scan = true, bool loadLibrary = true)
    {
        if (initialized) return;
        initialized = true;
        await RunAsync(async () =>
        {
            if (loadLibrary) await library.InitializeAsync();
            SyncSettings();
            ReplaceEntries(library.Entries());
            StatusMessage = Loc.Get("Library.Loaded");
        });
        if (scan && CanWrite) await RefreshAsync();
    }

    private void SyncSettings()
    {
        CanWrite = library.CanWrite;
        CanRecover = library.CanRecover;
        Notice = library.Warning ?? "";
        RootsText = string.Join(Environment.NewLine, library.State.SourceRoots);
        ExclusionsText = string.Join(Environment.NewLine, library.State.Exclusions);
        DepthText = library.State.DiscoveryDepth.ToString();
        SelectedTheme = library.State.Theme;
        SelectedLanguage = Languages.FirstOrDefault(l => l.Code == library.State.UiLanguage) ?? Languages[0];
        EditorExecutable = library.State.Launch.EditorExecutable;
        SelectedTerminal = library.State.Launch.Terminal;
        OnPropertyChanged(nameof(EditorActionLabel));
        SourceRoots.Clear();
        foreach (var root in library.State.SourceRoots) SourceRoots.Add(root);
    }

    public bool HasSearchText => !string.IsNullOrEmpty(SearchText);
    partial void OnSearchTextChanged(string value)
    {
        OnPropertyChanged(nameof(HasSearchText));
        Refilter();
    }
    partial void OnTechnologyFilterChanged(string value) => Refilter();
    partial void OnSortByChanged(string value) => Refilter();
    partial void OnNoticeChanged(string value) => OnPropertyChanged(nameof(HasNotice));
    partial void OnIsBusyChanged(bool value) { OnPropertyChanged(nameof(CanEdit)); OnPropertyChanged(nameof(CanLaunch)); OnPropertyChanged(nameof(IsScanning)); }
    partial void OnCanWriteChanged(bool value) { OnPropertyChanged(nameof(CanEdit)); OnPropertyChanged(nameof(CanLaunch)); }
    partial void OnFavoritesOnlyChanged(bool value)
    {
        OnPropertyChanged(nameof(LibraryTitle));
        NotifyNavigation();
        Refilter();
    }
    partial void OnSelectedProjectChanged(ProjectViewModel? value)
    {
        OnPropertyChanged(nameof(HasSelection));
        OnPropertyChanged(nameof(CanLaunch));
        DisplayNameText = value?.Name ?? "";
    }
    partial void OnIsSettingsOpenChanged(bool value)
    {
        OnPropertyChanged(nameof(IsLibraryOpen));
        NotifyNavigation();
    }

    [RelayCommand] private void ShowAllProjects() { FavoritesOnly = false; IsSettingsOpen = false; }
    [RelayCommand] private void ShowFavorites() { FavoritesOnly = true; IsSettingsOpen = false; }
    [RelayCommand] private void ShowSettings() => IsSettingsOpen = true;
    [RelayCommand] private void CancelScan() => scanCancellation?.Cancel();
    [RelayCommand] private Task OpenEditorAsync() => LaunchAsync(LaunchTarget.Editor);
    [RelayCommand] private Task OpenTerminalAsync() => LaunchAsync(LaunchTarget.Terminal);
    [RelayCommand] private Task OpenExplorerAsync() => LaunchAsync(LaunchTarget.Explorer);

    private async Task LaunchAsync(LaunchTarget target)
    {
        if (!CanLaunch || SelectedProject is not { } selected) return;
        var finished = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        activeLaunch = finished;
        IsLaunching = true;
        try
        {
            var tool = await launcher.LaunchAsync(selected.DirectoryPath, target, library.State.Launch);
            StatusMessage = Loc.Format("Library.Opened", tool);
            try { await library.RecordOpenedAsync(selected.Entry.Id); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
            {
                Notice = Loc.Format("Progress.OpenedNotSaved", tool, ex.Message);
            }
            ReplaceEntries(library.Entries());
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException)
        {
            Notice = ex.Message;
            StatusMessage = Loc.Get("Library.OpenFailed");
        }
        finally { IsLaunching = false; finished.TrySetResult(); }
    }

    public async Task RelocateProjectAsync(Guid id, string path)
    {
        await RunAsync(async () =>
        {
            if (!CanWrite) return;
            await library.RelocateAsync(id, path);
            Notice = "";
            ReplaceEntries(library.Entries());
            SelectedProject = Projects.FirstOrDefault(p => p.Entry.Id == id) ?? SelectedProject;
            StatusMessage = Loc.Get("Library.Relocated");
        });
        await RefreshGitAsync();
    }

    [RelayCommand]
    private async Task RefreshAsync()
    {
        if (!CanEdit) return;
        gitCancellation?.Cancel();
        await gitTask;
        var cancelled = false;
        await RunAsync(async () =>
        {
            Notice = "";
            using var cancellation = new CancellationTokenSource();
            scanCancellation = cancellation;
            OnPropertyChanged(nameof(IsScanning));
            OnPropertyChanged(nameof(CanLaunch));
            var partial = new Dictionary<string, DiscoveredProject>(ProjectPaths.Comparer);
            var lastUpdate = DateTime.UtcNow;
            var progress = new Progress<ScanProgress>(update =>
            {
                if (scanCancellation != cancellation) return;
                partial[update.Project.Path] = update.Project;
                StatusMessage = Loc.Format("Library.Scanning", update.Count);
                if ((DateTime.UtcNow - lastUpdate).TotalMilliseconds < 100) return;
                ReplaceEntries(library.Entries(partial.Values));
                lastUpdate = DateTime.UtcNow;
            });
            try
            {
                var result = await library.RefreshAsync(progress, cancellation.Token);
                cancelled = result.Cancelled;
                Notice = string.Join(Environment.NewLine, result.Warnings);
                StatusMessage = result.Cancelled ? Loc.Get("Library.ScanCancelled") : Loc.Get("Library.ScanComplete");
            }
            finally
            {
                scanCancellation = null;
                OnPropertyChanged(nameof(IsScanning));
                ReplaceEntries(library.Entries());
            }
        });
        if (!cancelled) await RefreshGitAsync(force: true);
    }

    public async Task AddProjectAsync(string path)
    {
        await RunAsync(async () =>
        {
            if (!CanWrite) return;
            await library.AddAsync(path);
            ReplaceEntries(library.Entries());
            StatusMessage = Loc.Get("Library.Added");
        });
        await RefreshGitAsync();
    }

    [RelayCommand]
    private Task ToggleFavoriteAsync() => RunAsync(async () =>
    {
        if (SelectedProject is not { } selected || !CanWrite) return;
        await library.SetFavoriteAsync(selected.Entry.Id, !selected.IsFavorite);
        ReplaceEntries(library.Entries());
        StatusMessage = Loc.Get("Library.FavoriteSaved");
    });

    [RelayCommand]
    private Task RenameAsync() => RunAsync(async () =>
    {
        if (SelectedProject is not { } selected || !CanWrite) return;
        await library.RenameAsync(selected.Entry.Id, DisplayNameText);
        ReplaceEntries(library.Entries());
        StatusMessage = Loc.Get("Project.NameSaved");
    });

    [RelayCommand]
    private Task RemoveProjectAsync() => RunAsync(async () =>
    {
        if (SelectedProject is not { } selected || !CanWrite) return;
        await library.RemoveAsync(selected.Entry.Id);
        SyncSettings();
        ReplaceEntries(library.Entries());
        StatusMessage = Loc.Get("Project.Removed");
    });

    [RelayCommand]
    private async Task SaveSettingsAsync()
    {
        var saved = false;
        await RunAsync(async () =>
        {
            if (!CanWrite) return;
            if (!int.TryParse(DepthText, out var depth)) throw new ArgumentException(Loc.Get("Validation.DepthInteger"));
            if (depth is < 0 or > 10) throw new ArgumentException(Loc.Get("Validation.DepthRange"));
            await library.ConfigureAsync(Lines(RootsText), Lines(ExclusionsText), depth, SelectedTheme,
                new LaunchPreferences { EditorExecutable = EditorExecutable.Trim(), Terminal = SelectedTerminal }, SelectedLanguage?.Code ?? "system");
            SyncSettings();
            StatusMessage = Loc.Get("Settings.Saved");
            saved = true;
        });
        if (saved) await RefreshAsync();
    }

    [RelayCommand]
    private async Task RecoverBackupAsync()
    {
        await RunAsync(async () =>
        {
            await library.RecoverAsync();
            SyncSettings();
            ReplaceEntries(library.Entries());
            StatusMessage = Loc.Get("Library.Recovered");
        });
        if (CanWrite) await RefreshAsync();
    }

    public void RequestCancellation() { scanCancellation?.Cancel(); gitCancellation?.Cancel(); checkCancellation?.Cancel(); }

    public async Task ShutdownAsync()
    {
        shuttingDown = true;
        OnPropertyChanged(nameof(CanEdit));
        OnPropertyChanged(nameof(CanLaunch));
        StatusMessage = Loc.Get("Library.Closing");
        RequestCancellation();
        await Task.WhenAll(activeOperation?.Task ?? Task.CompletedTask, activeLaunch?.Task ?? Task.CompletedTask, gitTask);
    }

    private async Task RunAsync(Func<Task> operation)
    {
        if (IsBusy || shuttingDown) return;
        var finished = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        activeOperation = finished;
        IsBusy = true;
        try { await operation(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException)
        {
            Notice = ex.Message;
            StatusMessage = Loc.Get("Library.OperationFailed");
        }
        finally { IsBusy = false; finished.TrySetResult(); }
    }

    private static string[] Lines(string value) => value.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    private void NotifyNavigation()
    {
        OnPropertyChanged(nameof(IsAllProjectsSelected));
        OnPropertyChanged(nameof(IsFavoritesSelected));
    }
    private void ReplaceEntries(ProjectEntry[] entries)
    {
        var selectedId = SelectedProject?.Entry.Id;
        var previousGit = allProjects.ToDictionary(p => p.DirectoryPath, p => p.Git, ProjectPaths.Comparer);
        allProjects = entries.Select(entry => new ProjectViewModel(entry with
        {
            Git = previousGit.GetValueOrDefault(entry.DirectoryPath) ?? gitService.Cached(entry.DirectoryPath) ?? entry.Git
        }) { Dependencies = dependencyReports.GetValueOrDefault(entry.DirectoryPath) ?? library.Cache.FirstOrDefault(p => ProjectPaths.Comparer.Equals(p.Path, entry.DirectoryPath))?.Dependencies }).ToList();
        var technologies = allProjects.SelectMany(p => p.Technologies).Distinct().Order().ToArray();
        foreach (var technology in technologies)
            if (!TechnologyOptions.Contains(technology)) TechnologyOptions.Add(technology);
        Refilter(selectedId);
    }
    public Task MoveFavoriteAsync(Guid id, Guid target, bool after) => RunAsync(async () =>
    {
        if (!FavoritesOnly || !CanWrite) return;
        await library.MoveFavoriteAsync(id, target, after);
        Refilter(id);
        StatusMessage = Loc.Get("Library.OrderSaved");
    });
    public async Task MoveSelectedFavoriteAsync(int direction)
    {
        if (!FavoritesOnly || SelectedProject is not { } selected) return;
        var index = Projects.IndexOf(selected);
        var target = index + direction;
        if (target >= 0 && target < Projects.Count)
            await MoveFavoriteAsync(selected.Entry.Id, Projects[target].Entry.Id, direction > 0);
    }
    private void Refilter() => Refilter(SelectedProject?.Entry.Id);
    private void Refilter(Guid? selectedId)
    {
        var query = SearchText.Trim();
        var matches = allProjects.Where(p => (!FavoritesOnly || p.IsFavorite) &&
            MatchesGitFilter(p) &&
            (TechnologyFilter == "All technologies" || p.Technologies.Contains(TechnologyFilter)) &&
            (p.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
             p.DirectoryPath.Contains(query, StringComparison.OrdinalIgnoreCase) ||
             p.Technologies.Any(t => t.Contains(query, StringComparison.OrdinalIgnoreCase))));
        var favoriteOrder = library.FavoriteIds().Select((id, index) => (id, index)).ToDictionary(p => p.id, p => p.index);
        matches = FavoritesOnly ? matches.OrderBy(p => favoriteOrder.GetValueOrDefault(p.Entry.Id, int.MaxValue)) : SortBy == "Last opened"
            ? matches.OrderByDescending(p => p.Entry.LastOpenedUtc).ThenBy(p => p.Name, StringComparer.OrdinalIgnoreCase)
            : matches.OrderBy(p => p.Name, StringComparer.OrdinalIgnoreCase);
        Projects.Clear();
        foreach (var project in matches) Projects.Add(project);
        SelectedProject = Projects.FirstOrDefault(p => p.Entry.Id == selectedId) ?? Projects.FirstOrDefault();
        OnPropertyChanged(nameof(ResultSummary));
        OnPropertyChanged(nameof(HasNoResults));
    }

    private bool MatchesGitFilter(ProjectViewModel project) => GitFilter switch
    {
        "All Git states" => true,
        "Clean" => project.GitClean,
        "Modified" => project.Git.Availability == GitAvailability.Available && project.Git.HasTrackedChanges,
        "Untracked" => project.Git.Availability == GitAvailability.Available && project.Git.HasUntrackedFiles,
        "Conflicts" => project.Git.Availability == GitAvailability.Available && project.Git.HasConflicts,
        "Detached HEAD" => project.Git.Availability == GitAvailability.Available && project.Git.IsDetached,
        "No commits" => project.Git.Availability == GitAvailability.Available && !project.Git.HasCommits,
        "Not a repository" => project.Git.Availability == GitAvailability.NotRepository,
        "Unavailable" => project.GitUnavailable,
        _ => true
    };
}

