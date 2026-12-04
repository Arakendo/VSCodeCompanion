namespace VSCodeCompanion.Core;

// All durable mutations use the same gate and publish state only after a successful write.
public sealed class ProjectLibraryService(ILibraryStore store, IProjectDiscovery discovery)
{
    private readonly SemaphoreSlim gate = new(1, 1);
    public LibraryState State { get; private set; } = new();
    public DiscoveredProject[] Cache { get; private set; } = [];
    public bool CanWrite { get; private set; }
    public bool CanRecover { get; private set; }
    public string? Warning { get; private set; }

    public async Task InitializeAsync()
    {
        await gate.WaitAsync();
        try
        {
            var loaded = await store.LoadAsync();
            State = loaded.State;
            Cache = loaded.Cache;
            CanWrite = loaded.CanWrite;
            CanRecover = loaded.CanRecover;
            Warning = loaded.Warning;
        }
        finally { gate.Release(); }
    }

    public async Task RecoverAsync()
    {
        await gate.WaitAsync();
        try { await store.RecoverBackupAsync(); }
        finally { gate.Release(); }
        await InitializeAsync();
    }

    private static Guid[] OrderedFavorites(LibraryState state)
    {
        var favorites = state.Projects.Where(p => p.IsFavorite).ToArray();
        var valid = favorites.Select(p => p.Id).ToHashSet();
        return state.FavoriteOrder.Where(valid.Contains).Concat(favorites
            .OrderBy(p => p.DisplayName ?? System.IO.Path.GetFileName(p.Path), StringComparer.OrdinalIgnoreCase)
            .Select(p => p.Id)).Distinct().ToArray();
    }
    public Guid[] FavoriteIds() => OrderedFavorites(State);
    public Task SetFavoriteAsync(Guid id, bool favorite) => MutateAsync(state => state with
    {
        FavoriteOrder = favorite ? OrderedFavorites(state).Append(id).Distinct().ToArray() : OrderedFavorites(state).Where(p => p != id).ToArray(),
        Projects = state.Projects.Select(p => p.Id == id ? p with { IsFavorite = favorite } : p).ToArray()
    });
    public Task MoveFavoriteAsync(Guid id, Guid target, bool after) => MutateAsync(state =>
    {
        var order = OrderedFavorites(state).ToList();
        if (id == target || !order.Contains(id) || !order.Contains(target)) return state;
        order.Remove(id);
        order.Insert(order.IndexOf(target) + (after ? 1 : 0), id);
        return state with { FavoriteOrder = order.ToArray() };
    });

    public Task RenameAsync(Guid id, string name) => MutateAsync(state => state with
    {
        Projects = state.Projects.Select(p => p.Id == id ? p with { DisplayName = string.IsNullOrWhiteSpace(name) ? null : name.Trim() } : p).ToArray()
    });

    public Task ConfigureAsync(string[] roots, string[] exclusions, int depth, string theme, LaunchPreferences? launch = null, string? uiLanguage = null)
    {
        if (depth is < 0 or > 10) throw new ArgumentException("Discovery depth must be between 0 and 10.");
        if (theme is not ("Dark" or "Light" or "System")) throw new ArgumentException("Unknown theme.");
        if (uiLanguage is not (null or "system" or "en" or "ar")) throw new ArgumentException("Unsupported UI language.");
        launch?.Validate();
        var normalizedRoots = ProjectPaths.Collapse(roots);
        var normalizedExclusions = ProjectPaths.Collapse(exclusions);
        return MutateAsync(state => state with
        {
            SourceRoots = normalizedRoots, Exclusions = normalizedExclusions, DiscoveryDepth = depth, Theme = theme,
            Launch = launch ?? state.Launch,
            UiLanguage = uiLanguage ?? state.UiLanguage,
            Projects = state.Projects.Where(p => p.IsManual || !normalizedExclusions.Any(exclusion => ProjectPaths.Contains(exclusion, p.Path))).ToArray()
        });
    }

    public Task RecordOpenedAsync(Guid id) => MutateAsync(state => state with
    {
        Projects = state.Projects.Select(p => p.Id == id ? p with { LastOpenedUtc = DateTimeOffset.UtcNow } : p).ToArray()
    });

    public async Task RelocateAsync(Guid id, string path, CancellationToken token = default)
    {
        path = ProjectPaths.Normalize(path);
        var detected = await discovery.InspectAsync(path, token);
        if (detected.Availability != FolderAvailability.Available)
            throw new IOException($"Cannot use this folder: {detected.Availability}. Choose an accessible project folder.");
        string? oldPath = null;
        await MutateAsync(state =>
        {
            var existing = state.Projects.Single(p => p.Id == id);
            if (state.Projects.Any(p => p.Id != id && ProjectPaths.Comparer.Equals(p.Path, path)))
                throw new InvalidOperationException("That folder already belongs to another library entry.");
            oldPath = existing.Path;
            // Explicit relocation registers the destination, including destinations outside scan roots.
            return state with
            {
                Projects = state.Projects.Select(p => p.Id == id ? p with { Path = path, IsManual = true } : p).ToArray()
            };
        });
        Cache = Cache.Where(p => !ProjectPaths.Comparer.Equals(p.Path, oldPath) &&
            !ProjectPaths.Comparer.Equals(p.Path, path)).Append(detected).ToArray();
        // Cache is disposable; metadata above is already durable.
        try { await store.SaveCacheAsync(Cache); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    public Task RemoveAsync(Guid id) => MutateAsync(state =>
    {
        var project = state.Projects.Single(p => p.Id == id);
        // Exclusions prune automatic descendants; explicitly registered descendants survive.
        var needsExclusion = state.SourceRoots.Any(root => ProjectPaths.Contains(root, project.Path));
        return state with
        {
            Exclusions = needsExclusion ? ProjectPaths.Collapse(state.Exclusions.Append(project.Path)) : state.Exclusions,
            Projects = state.Projects.Where(p => p.Id != id &&
                (p.IsManual || !needsExclusion || !ProjectPaths.Contains(project.Path, p.Path))).ToArray()
        };
    });

    public async Task AddAsync(string path, CancellationToken token = default)
    {
        path = ProjectPaths.Normalize(path);
        var detected = await discovery.InspectAsync(path, token);
        if (detected.Availability != FolderAvailability.Available)
            throw new IOException($"Cannot add this folder: {detected.Availability}.");
        await MutateAsync(state =>
        {
            var existing = state.Projects.FirstOrDefault(p => ProjectPaths.Comparer.Equals(p.Path, path));
            var entry = existing is null ? new ProjectMetadata(Guid.NewGuid(), path, IsManual: true) : existing with { IsManual = true };
            return state with { Projects = state.Projects.Where(p => p.Id != entry.Id).Append(entry).ToArray() };
        });
        Cache = Cache.Where(p => !ProjectPaths.Comparer.Equals(p.Path, path)).Append(detected).ToArray();
    }

    public async Task InspectProjectAsync(Guid id, CancellationToken token)
    {
        var project = State.Projects.Single(p => p.Id == id);
        var detected = await discovery.InspectAsync(project.Path, token);
        await gate.WaitAsync(token);
        try
        {
            if (!CanWrite) throw new InvalidOperationException("Library is read-only.");
            var previous = Cache.FirstOrDefault(p => ProjectPaths.Comparer.Equals(p.Path, project.Path));
            if (previous is not null)
                detected = detected.Availability == FolderAvailability.Available
                    ? detected with { Dependencies = previous.Dependencies }
                    : previous with { Availability = detected.Availability };
            Cache = Cache.Where(p => !ProjectPaths.Comparer.Equals(p.Path, project.Path)).Append(detected).ToArray();
            await store.SaveCacheAsync(Cache);
        }
        finally { gate.Release(); }
    }

    public async Task SaveDependencyReportAsync(string path, DependencyReport report)
    {
        await gate.WaitAsync();
        try
        {
            if (!CanWrite) throw new InvalidOperationException("Library is read-only.");
            Cache = Cache.Select(p => ProjectPaths.Comparer.Equals(p.Path, path) ? p with { Dependencies = report } : p).ToArray();
            await store.SaveCacheAsync(Cache);
        }
        finally { gate.Release(); }
    }

    public async Task<ScanResult> RefreshAsync(IProgress<ScanProgress>? progress, CancellationToken token)
    {
        var result = await discovery.ScanAsync(State, progress, token);
        await MutateAsync(state =>
        {
            var projects = state.Projects.ToDictionary(p => p.Path, ProjectPaths.Comparer);
            foreach (var found in result.Projects)
            {
                // Existing metadata always wins, including changes made during the scan.
                if (!projects.ContainsKey(found.Path) && found.Availability == FolderAvailability.Available &&
                    !state.Exclusions.Any(exclusion => ProjectPaths.Contains(exclusion, found.Path)))
                    projects.Add(found.Path, new ProjectMetadata(Guid.NewGuid(), found.Path));
            }
            return state with { Projects = projects.Values.ToArray() };
        });
        var cache = Cache.ToDictionary(p => p.Path, ProjectPaths.Comparer);
        foreach (var resultProject in result.Projects)
        {
            cache.TryGetValue(resultProject.Path, out var previous);
            cache[resultProject.Path] = previous is not null && resultProject.Availability != FolderAvailability.Available
                ? previous with { Availability = resultProject.Availability }
                : resultProject with { Dependencies = previous?.Dependencies };
        }
        Cache = cache.Values.ToArray();
        try { await store.SaveCacheAsync(Cache); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return result with { Warnings = [..result.Warnings, $"Discovery cache could not be saved: {ex.Message}"] };
        }
        return result;
    }

    private async Task MutateAsync(Func<LibraryState, LibraryState> change)
    {
        await gate.WaitAsync();
        try
        {
            if (!CanWrite) throw new InvalidOperationException(Warning ?? "Library is read-only.");
            var next = change(State);
            await store.SaveAsync(next);
            State = next;
        }
        finally { gate.Release(); }
    }

    public ProjectEntry[] Entries(IEnumerable<DiscoveredProject>? discoveries = null)
    {
        var detected = Cache.Concat(discoveries ?? []).GroupBy(p => p.Path, ProjectPaths.Comparer)
            .ToDictionary(g => g.Key, g => g.Last(), ProjectPaths.Comparer);
        var metadata = State.Projects.ToList();
        foreach (var item in discoveries ?? [])
            if (!metadata.Any(p => ProjectPaths.Comparer.Equals(p.Path, item.Path)))
                metadata.Add(new ProjectMetadata(Guid.NewGuid(), item.Path));
        return metadata.Select(p =>
        {
            detected.TryGetValue(p.Path, out var info);
            return new ProjectEntry(p.Id, p.DisplayName ?? System.IO.Path.GetFileName(p.Path), p.Path,
                info?.Technologies ?? [], info?.Components ?? [],
                new(info?.HasGit == false ? GitAvailability.NotRepository : GitAvailability.Unavailable), p.IsFavorite,
                info?.Availability ?? FolderAvailability.Unknown, info?.ScannedUtc, p.LastOpenedUtc);
        }).ToArray();
    }
}

