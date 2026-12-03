using System.Text.Json;
using VSCodeCompanion.Core;

namespace VSCodeCompanion.Infrastructure;

public sealed class JsonLibraryStore(string directory) : ILibraryStore
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };
    private readonly SemaphoreSlim gate = new(1, 1);
    private string MetadataPath => Path.Combine(directory, "library.json");
    private string BackupPath => MetadataPath + ".bak";
    private bool writable;

    public async Task<LibraryLoad> LoadAsync()
    {
        await gate.WaitAsync();
        try
        {
            writable = false;
            LibraryState state;
            try { state = await ReadStateAsync(MetadataPath); }
            catch (FileNotFoundException)
            {
                // A backup with a missing primary is a recovery case, not a new library.
                if (File.Exists(BackupPath)) return new(new(), [], "Library file is missing. Restore the backup to continue.", false, await ValidBackupAsync());
                state = new();
            }
            catch (DirectoryNotFoundException) { state = new(); }
            catch (FutureSchemaException ex) { return new(new(), [], ex.Message, false); }
            catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException or ArgumentException)
            {
                return new(new(), [], $"Library cannot be loaded: {ex.Message} Original files are preserved.", false, await ValidBackupAsync());
            }

            DiscoveredProject[] cache = [];
            string? warning = null;
            try
            {
                cache = JsonSerializer.Deserialize<DiscoveredProject[]>(await File.ReadAllTextAsync(Path.Combine(directory, "discovery-cache.json")), Options) ?? [];
                if (cache.Any(p => p is null || !Path.IsPathFullyQualified(p.Path) || p.Technologies is null || p.Components is null ||
                    p.Technologies.Any(string.IsNullOrWhiteSpace) || p.Components.Any(string.IsNullOrWhiteSpace) || !Enum.IsDefined(p.Availability) || (p.Dependencies is { } report &&
                    (report.Packages is null || report.Warnings is null || report.Warnings.Any(w => w is null) ||
                     report.Packages.Any(f => f is null || string.IsNullOrWhiteSpace(f.Id) || string.IsNullOrWhiteSpace(f.Version) || f.Advisories is null || f.Advisories.Any(a => a is null))))))
                    throw new JsonException("Invalid discovery cache.");
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or ArgumentException)
            {
                if (ex is not FileNotFoundException and not DirectoryNotFoundException) warning = "Discovery cache was ignored; refresh will rebuild it.";
                cache = [];
            }
            writable = true;
            return new(state, cache, warning);
        }
        finally { gate.Release(); }
    }

    public async Task SaveAsync(LibraryState state)
    {
        await gate.WaitAsync();
        try
        {
            if (!writable) throw new InvalidOperationException("Library storage is read-only until loaded or recovered.");
            Validate(state);
            await AtomicWriteAsync(MetadataPath, JsonSerializer.Serialize(state, Options), BackupPath);
        }
        finally { gate.Release(); }
    }

    public async Task SaveCacheAsync(DiscoveredProject[] cache)
    {
        await gate.WaitAsync();
        try
        {
            if (!writable) return;
            await AtomicWriteAsync(Path.Combine(directory, "discovery-cache.json"), JsonSerializer.Serialize(cache, Options), null);
        }
        finally { gate.Release(); }
    }

    public async Task RecoverBackupAsync()
    {
        await gate.WaitAsync();
        try
        {
            // Do not roll back a newer schema, even if an older backup happens to exist.
            try { _ = await ReadStateAsync(MetadataPath); }
            catch (FutureSchemaException) { throw; }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or ArgumentException) { }
            var backup = await ReadStateAsync(BackupPath);
            if (File.Exists(MetadataPath))
                File.Copy(MetadataPath, MetadataPath + $".preserved-{Guid.NewGuid():N}");
            await AtomicWriteAsync(MetadataPath, JsonSerializer.Serialize(backup, Options), null);
            writable = true;
        }
        finally { gate.Release(); }
    }

    private async Task<bool> ValidBackupAsync()
    {
        try { _ = await ReadStateAsync(BackupPath); return true; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or ArgumentException or FutureSchemaException) { return false; }
    }

    private static async Task<LibraryState> ReadStateAsync(string path)
    {
        using var json = JsonDocument.Parse(await File.ReadAllTextAsync(path));
        if (json.RootElement.ValueKind != JsonValueKind.Object ||
            !json.RootElement.TryGetProperty("SchemaVersion", out var schema) || schema.ValueKind != JsonValueKind.Number || !schema.TryGetInt32(out var version))
            throw new JsonException("Missing schema version.");
        if (version > 1) throw new FutureSchemaException("This library was saved by a newer version. It will not be overwritten.");
        if (version != 1) throw new JsonException("Unsupported library schema.");
        var state = json.Deserialize<LibraryState>(Options) ?? throw new JsonException("Empty library.");
        Validate(state);
        return state;
    }

    private static void Validate(LibraryState state)
    {
        if (state.SchemaVersion != 1 || state.SourceRoots is null || state.Exclusions is null || state.Projects is null || state.FavoriteOrder is null ||
            state.Launch is null || state.DiscoveryDepth is < 0 or > 10 || state.Theme is not ("Dark" or "Light" or "System"))
            throw new JsonException("Invalid library settings.");
        state.Launch.Validate();
        foreach (var path in state.SourceRoots.Concat(state.Exclusions)) _ = ProjectPaths.Normalize(path);
        var ids = new HashSet<Guid>();
        var paths = new HashSet<string>(ProjectPaths.Comparer);
        foreach (var project in state.Projects)
            if (project is null || project.Id == Guid.Empty || !ids.Add(project.Id) || !paths.Add(ProjectPaths.Normalize(project.Path)))
                throw new JsonException("Invalid or duplicate project identity.");
    }

    private static async Task AtomicWriteAsync(string path, string contents, string? backup)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temporary = path + $".{Guid.NewGuid():N}.tmp";
        try
        {
            await using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096, FileOptions.Asynchronous | FileOptions.WriteThrough))
            {
                await using var writer = new StreamWriter(stream, leaveOpen: true);
                await writer.WriteAsync(contents);
                await writer.FlushAsync();
                stream.Flush(true);
            }
            if (File.Exists(path)) File.Replace(temporary, path, backup);
            else File.Move(temporary, path);
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }

    private sealed class FutureSchemaException(string message) : IOException(message);
}

