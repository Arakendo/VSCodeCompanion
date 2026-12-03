using VSCodeCompanion.Core;

namespace VSCodeCompanion.Infrastructure;

public sealed class ProjectDiscoveryService : IProjectDiscovery
{
    private static readonly HashSet<string> Ignored = new(StringComparer.OrdinalIgnoreCase)
    {
        ".git", "node_modules", "bin", "obj", "target", ".venv", "venv", "__pycache__", ".local", ".vs", ".idea",
        "artifacts", "publishes", "dist", "build", "vendor", "vendor-ignored"
    };
    private const int DirectoryBudget = 20000;
    private const int ComponentBudget = 1000;

    public Task<ScanResult> ScanAsync(LibraryState state, IProgress<ScanProgress>? progress, CancellationToken cancellationToken) =>
        Task.Run(() => Scan(state, progress, cancellationToken), CancellationToken.None);

    public Task<DiscoveredProject> InspectAsync(string path, CancellationToken cancellationToken) =>
        Task.Run(() => Inspect(ProjectPaths.Normalize(path), [], cancellationToken), cancellationToken);

    private static ScanResult Scan(LibraryState state, IProgress<ScanProgress>? progress, CancellationToken token)
    {
        var found = new Dictionary<string, DiscoveredProject>(ProjectPaths.Comparer);
        var warnings = new List<string>();
        var visited = new HashSet<string>(ProjectPaths.Comparer);
        var cancelled = false;
        var budget = DirectoryBudget;
        void Publish(DiscoveredProject project)
        {
            found[project.Path] = project;
            progress?.Report(new(project, found.Count));
        }

        void Walk(string path, int depth)
        {
            token.ThrowIfCancellationRequested();
            if (state.Exclusions.Any(exclusion => ProjectPaths.Contains(exclusion, path)) || !visited.Add(path)) return;
            if (--budget < 0) return;
            try
            {
                if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0) return;
                var children = ReadEntries(path, warnings, token);
                if (children.Any(IsMarker))
                {
                    Publish(Inspect(path, warnings, token));
                    return;
                }
                if (depth >= state.DiscoveryDepth) return;
                foreach (var child in children.OrderBy(p => p, ProjectPaths.Comparer))
                {
                    token.ThrowIfCancellationRequested();
                    if (Ignored.Contains(Path.GetFileName(child))) continue;
                    try
                    {
                        var attributes = File.GetAttributes(child);
                        if ((attributes & FileAttributes.Directory) != 0 && (attributes & FileAttributes.ReparsePoint) == 0)
                            Walk(child, depth + 1);
                    }
                    catch (Exception ex) when (IsFolderError(ex)) { warnings.Add($"{child}: {ex.Message}"); }
                }
            }
            catch (Exception ex) when (IsFolderError(ex)) { warnings.Add($"{path}: {ex.Message}"); }
        }

        try
        {
            foreach (var root in ProjectPaths.Collapse(state.SourceRoots)) Walk(root, 0);
            // Refresh known paths directly: absent scan results never mean deletion.
            foreach (var known in state.Projects)
            {
                token.ThrowIfCancellationRequested();
                if (!found.ContainsKey(known.Path)) Publish(Inspect(known.Path, warnings, token));
            }
            if (budget < 0) warnings.Add($"Discovery stopped after {DirectoryBudget} directories. Add deeper projects manually.");
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { cancelled = true; }
        return new(found.Values.ToArray(), warnings.Distinct().ToArray(), cancelled);
    }

    private static DiscoveredProject Inspect(string path, List<string> warnings, CancellationToken token)
    {
        var technologies = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var components = new List<string>();
        var budget = ComponentBudget;
        var entryBudget = 10000;
        var hasGit = false;

        void Components(string folder, int depth)
        {
            token.ThrowIfCancellationRequested();
            if (--budget < 0) return;
            var entries = ReadEntries(folder, warnings, token).OrderBy(p => p, ProjectPaths.Comparer).ToArray();
            // Inspect this directory's manifests before descending into potentially large children.
            foreach (var item in entries)
            {
                token.ThrowIfCancellationRequested();
                if (Technology(Path.GetFileName(item)) is { } technology && !Directory.Exists(item))
                {
                    technologies.Add(technology);
                    components.Add(Path.GetRelativePath(path, item));
                }
            }
            foreach (var item in entries)
            {
                token.ThrowIfCancellationRequested();
                if (--entryBudget < 0) return;
                var name = Path.GetFileName(item);
                if (depth == 0 && name.Equals(".git", StringComparison.OrdinalIgnoreCase)) hasGit = true;
                if (Ignored.Contains(name)) continue;
                try
                {
                    var attributes = File.GetAttributes(item);
                    if ((attributes & FileAttributes.ReparsePoint) != 0) continue;
                    if ((attributes & FileAttributes.Directory) != 0)
                    {
                        // A nested repository is not a component of the parent.
                        if (depth < 3 && !File.Exists(Path.Combine(item, ".git")) && !Directory.Exists(Path.Combine(item, ".git")))
                            Components(item, depth + 1);
                    }
                    else if (name.EndsWith(".code-workspace", StringComparison.OrdinalIgnoreCase))
                        components.Add(Path.GetRelativePath(path, item));
                }
                catch (Exception ex) when (IsFolderError(ex)) { warnings.Add($"{item}: {ex.Message}"); }
            }
        }

        try
        {
            var attributes = File.GetAttributes(path);
            if ((attributes & FileAttributes.Directory) == 0) return new(path, [], [], false, FolderAvailability.Missing);
            Components(path, 0);
            if (budget < 0) warnings.Add($"{path}: component inspection limited to {ComponentBudget} directories.");
            if (entryBudget < 0) warnings.Add($"{path}: component inspection limited to 10000 entries.");
            return new(path, technologies.Order().ToArray(), components.ToArray(), hasGit, ScannedUtc: DateTimeOffset.UtcNow);
        }
        catch (Exception ex) when (IsFolderError(ex))
        {
            var availability = ex is DirectoryNotFoundException or FileNotFoundException ? FolderAvailability.Missing : FolderAvailability.Inaccessible;
            warnings.Add($"{path}: {ex.Message}");
            return new(path, [], [], false, availability, DateTimeOffset.UtcNow);
        }
    }

    private static string[] ReadEntries(string folder, List<string> warnings, CancellationToken token)
    {
        const int entryLimit = 5000;
        var entries = new List<string>();
        foreach (var entry in Directory.EnumerateFileSystemEntries(folder))
        {
            token.ThrowIfCancellationRequested();
            if (entries.Count == entryLimit)
            {
                warnings.Add($"{folder}: inspection limited to {entryLimit} entries; add missed projects manually.");
                break;
            }
            entries.Add(entry);
        }
        return entries.ToArray();
    }

    private static bool IsFolderError(Exception ex) => ex is IOException or UnauthorizedAccessException;
    private static bool IsMarker(string path) => Path.GetFileName(path).Equals(".git", StringComparison.OrdinalIgnoreCase) ||
        (Technology(Path.GetFileName(path)) is not null && !Directory.Exists(path));
    private static string? Technology(string name)
    {
        var extension = Path.GetExtension(name).ToLowerInvariant();
        if (extension is ".sln" or ".slnx" or ".csproj" or ".fsproj" or ".vbproj") return ".NET";
        if (extension == ".vcxproj" || name.Equals("CMakeLists.txt", StringComparison.OrdinalIgnoreCase)) return "C++";
        return name.ToLowerInvariant() switch
        {
            "cargo.toml" => "Rust",
            "package.json" => "Node",
            "pyproject.toml" or "requirements.txt" or "setup.py" => "Python",
            _ => null
        };
    }
}

