using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using VSCodeCompanion.Core;
namespace VSCodeCompanion.Infrastructure;

public sealed class BranchNotesStore(string directory) : IBranchNotesStore
{
    private readonly SemaphoreSlim gate = new(1, 1);
    private string Location(Guid project, string branch) => Path.Combine(directory, project.ToString("N"), Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(branch))) + ".json");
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
