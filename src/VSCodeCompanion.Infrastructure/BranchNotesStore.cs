using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using VSCodeCompanion.Core;
namespace VSCodeCompanion.Infrastructure;

public sealed class BranchNotesStore(string directory) : IBranchNotesStore, IBranchNotesImportStore
{
    private readonly SemaphoreSlim gate = new(1, 1);
    private string Location(Guid project, string branch) => Path.Combine(directory, project.ToString("N"), Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(branch))) + ".json");
    public async Task<string> ImportAsync(Guid project, string branch, BranchNotes expected, BranchNotes imported)
    {
        await gate.WaitAsync();
        try
        {
            var path = Location(project, branch);
            var exists = File.Exists(path);
            if (exists && new FileInfo(path).Length > 2 * 1024 * 1024) throw new IOException("Local notes exceed the 2 MiB limit.");
            var oldText = exists ? await File.ReadAllTextAsync(path) : null;
            var current = oldText is null ? new BranchNotes("", []) : JsonSerializer.Deserialize<BranchNotes>(oldText);
            if (JsonSerializer.Serialize(current) != JsonSerializer.Serialize(expected))
                throw new IOException("Local notes changed after preview. Reopen import to review the latest local notes.");
            var json = JsonSerializer.Serialize(imported);
            if (Encoding.UTF8.GetByteCount(json) > 2 * 1024 * 1024) throw new IOException("Imported notes exceed the 2 MiB local storage limit.");
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            var recovery = path + ".before-import-" + Guid.NewGuid().ToString("N") + ".json";
            var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                // Unique recovery files survive subsequent autosaves; normal .bak files do not.
                await using (var backup = new FileStream(recovery, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                { await backup.WriteAsync(Encoding.UTF8.GetBytes(oldText ?? JsonSerializer.Serialize(expected))); backup.Flush(true); }
                await using (var output = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough))
                { await output.WriteAsync(Encoding.UTF8.GetBytes(json)); output.Flush(true); }
                if (exists)
                {
                    if (!File.Exists(path) || await File.ReadAllTextAsync(path) != oldText) throw new IOException("Local notes changed during import. Nothing was replaced.");
                    File.Replace(temporary, path, null);
                }
                else File.Move(temporary, path);
                return recovery;
            }
            finally { if (File.Exists(temporary)) File.Delete(temporary); }
        }
        finally { gate.Release(); }
    }
    public async Task<BranchNotes> LoadAsync(Guid project, string branch)
    {
        await gate.WaitAsync();
        try
        {
            var path = Location(project, branch);
            if (!File.Exists(path)) return new("", []);
            if (new FileInfo(path).Length > 2 * 1024 * 1024) throw new IOException("Notes exceed the 2 MiB limit.");
            var notes = JsonSerializer.Deserialize<BranchNotes>(await File.ReadAllTextAsync(path));
            if (notes is null || notes.Scratchpad is null || notes.Tasks is null || notes.Tasks.Any(t => t is null || t.Text is null)) throw new IOException("Notes are invalid; original file preserved.");
            return notes;
        }
        finally { gate.Release(); }
    }
    public async Task SaveAsync(Guid project, string branch, BranchNotes notes)
    {
        await gate.WaitAsync();
        try
        {
            var path = Location(project, branch);
            var json = JsonSerializer.Serialize(notes);
            if (Encoding.UTF8.GetByteCount(json) > 2 * 1024 * 1024) throw new IOException("Notes exceed the 2 MiB limit.");
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            var temporary = path + ".tmp";
            try
            {
                await File.WriteAllTextAsync(temporary, json);
                if (File.Exists(path)) File.Replace(temporary, path, path + ".bak");
                else File.Move(temporary, path);
            }
            finally { if (File.Exists(temporary)) File.Delete(temporary); }
        }
        finally { gate.Release(); }
    }
}
