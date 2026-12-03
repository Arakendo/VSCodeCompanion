using System.Text.Json;
using VSCodeCompanion.Core;

namespace VSCodeCompanion.Infrastructure;

public sealed class NuGetSnapshotReader
{
    public async Task<(ResolvedPackage[] Packages, string[] Warnings)> ReadAsync(ProjectEntry entry, CancellationToken token)
    {
        var packages = new List<ResolvedPackage>();
        var warnings = new List<string>();
        var projects = entry.Components.Where(c => new[] { ".csproj", ".fsproj", ".vbproj" }.Contains(Path.GetExtension(c).ToLowerInvariant())).Distinct().ToArray();
        if (projects.Length == 0) warnings.Add("No individual .NET project files were discovered. Refresh discovery or add the project folder explicitly.");
        if (projects.Length > 200) warnings.Add("Only the first 200 project files were inspected.");
        foreach (var component in projects.Take(200))
        {
            token.ThrowIfCancellationRequested();
            try
            {
                var project = Path.GetFullPath(Path.Combine(entry.DirectoryPath, component));
                RequireLocalPath(entry.DirectoryPath, project);
                var folder = Path.GetDirectoryName(project)!;
                var assets = Path.Combine(folder, "obj", "project.assets.json");
                var snapshot = File.Exists(assets) ? assets : Path.Combine(folder, "packages.lock.json");
                RequireLocalPath(entry.DirectoryPath, snapshot);
                if (!File.Exists(snapshot)) { warnings.Add($"{component}: no resolved package snapshot. Restore this project in your development tools first."); continue; }
                if (new FileInfo(snapshot).Length > 16 * 1024 * 1024) throw new IOException("Package snapshot exceeds 16 MiB.");
                using var json = JsonDocument.Parse(await File.ReadAllTextAsync(snapshot, token));
                var parsed = snapshot == assets ? ReadAssets(json.RootElement, component) : ReadLock(json.RootElement, component);
                packages.AddRange(parsed);
                if (packages.Count > 20000) throw new InvalidDataException("Package inspection exceeds 20,000 entries.");
                var stamp = File.GetLastWriteTimeUtc(snapshot);
                if (File.GetLastWriteTimeUtc(project) > stamp || AncestorInputs(folder, entry.DirectoryPath).Any(f => File.GetLastWriteTimeUtc(f) > stamp))
                    warnings.Add($"{component}: project inputs are newer than the resolved snapshot; results may be stale.");
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or ArgumentException or InvalidOperationException or KeyNotFoundException or FormatException)
            {
                warnings.Add($"{component}: {ex.Message}");
            }
        }
        return (packages.Take(20000).Distinct().ToArray(), warnings.ToArray());
    }

    private static IEnumerable<string> AncestorInputs(string folder, string root)
    {
        for (var current = new DirectoryInfo(folder); current is not null && ProjectPaths.Contains(root, current.FullName); current = current.Parent)
            foreach (var name in new[] { "Directory.Packages.props", "Directory.Build.props", "Directory.Build.targets", "NuGet.Config" })
            { var file = Path.Combine(current.FullName, name); if (File.Exists(file)) yield return file; }
    }

    private static void RequireLocalPath(string root, string path)
    {
        if (!ProjectPaths.Contains(root, path)) throw new IOException("Snapshot path is outside the project folder.");
        for (var current = path; ProjectPaths.Contains(root, current); current = Path.GetDirectoryName(current)!)
        {
            if ((File.Exists(current) || Directory.Exists(current)) && (File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0)
                throw new IOException("Linked snapshot paths are not inspected.");
            if (ProjectPaths.Comparer.Equals(ProjectPaths.Normalize(current), ProjectPaths.Normalize(root))) break;
        }
    }

    public static ResolvedPackage[] ReadAssets(JsonElement root, string component)
    {
        if (root.GetProperty("version").GetInt32() is not (3 or 4)) throw new JsonException("Unsupported assets schema.");
        var direct = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var framework in root.GetProperty("project").GetProperty("frameworks").EnumerateObject())
            if (framework.Value.TryGetProperty("dependencies", out var dependencies))
                foreach (var dependency in dependencies.EnumerateObject()) direct.Add(dependency.Name);
        var results = new List<ResolvedPackage>();
        foreach (var library in root.GetProperty("libraries").EnumerateObject())
        {
            if (library.Value.GetProperty("type").GetString() != "package") continue;
            var slash = library.Name.LastIndexOf('/');
            if (slash <= 0) throw new JsonException("Malformed package identity.");
            var id = library.Name[..slash];
            results.Add(new(id, library.Name[(slash + 1)..], direct.Contains(id), component));
        }
        return results.ToArray();
    }

    public static ResolvedPackage[] ReadLock(JsonElement root, string component)
    {
        if (root.GetProperty("version").GetInt32() is not (1 or 2)) throw new JsonException("Unsupported lock schema.");
        var results = new List<ResolvedPackage>();
        foreach (var framework in root.GetProperty("dependencies").EnumerateObject())
            foreach (var package in framework.Value.EnumerateObject())
            {
                var type = package.Value.GetProperty("type").GetString();
                if (type == "Project") continue;
                if (type is not ("Direct" or "Transitive" or "CentralTransitive")) throw new JsonException("Unknown dependency type.");
                results.Add(new(package.Name, package.Value.GetProperty("resolved").GetString() ?? throw new JsonException("Missing version."), type == "Direct", component));
            }
        return results.Distinct().ToArray();
    }
}
