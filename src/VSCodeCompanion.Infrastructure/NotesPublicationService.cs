using System.Security.Cryptography;
using System.Text;
using VSCodeCompanion.Core;
namespace VSCodeCompanion.Infrastructure;

public sealed class NotesPublicationService : INotesPublicationService, INotesImportService
{
    private readonly SemaphoreSlim gate = new(1, 1);
    public async Task<NotesImportPreview> PreviewImportAsync(string repository, string branchRef, CancellationToken token)
    {
        var source = await PreviewAsync(repository, branchRef, new("", []), token);
        if (source.PreviousText is null) throw new IOException("No published notes exist for this branch in the current working tree.");
        return new(source, NotesMarkdownCodec.Decode(source.PreviousText).Notes);
    }
    public async Task<BranchNotes> ValidateImportAsync(NotesImportPreview preview, CancellationToken token)
    {
        var current = await PreviewImportAsync(preview.Source.RepositoryRoot, preview.Source.BranchRef, token);
        if (current.Source.Head != preview.Source.Head || current.Source.PreviousHash != preview.Source.PreviousHash)
            throw new IOException("Repository notes or checkout changed after preview. Refresh the preview; local notes were preserved.");
        return current.Notes;
    }
    private static async Task<string> Git(string path, CancellationToken token, params string[] args)
    {
        var request = GitStatusReader.BuildRequest(GitStatusReader.FindGit() ?? throw new IOException("Git not found."), path);
        request.ArgumentList.Clear();
        foreach (var arg in new[] { "--no-optional-locks", "--no-pager", "-c", "core.fsmonitor=false" }.Concat(args)) request.ArgumentList.Add(arg);
        var result = await BoundedProcessRunner.RunAsync(request, TimeSpan.FromSeconds(15), token);
        if (result.ExitCode != 0) throw new IOException("Cannot inspect repository: " + result.Error.Trim()[..Math.Min(500, result.Error.Trim().Length)]);
        return result.Output.TrimEnd('\r', '\n');
    }
    public static string FileName(string branchRef)
    {
        if (!branchRef.StartsWith("refs/heads/", StringComparison.Ordinal)) throw new ArgumentException("Only local branch notes can be published.");
        var slug = new string(branchRef[11..].Take(40).Select(c => char.IsAsciiLetterOrDigit(c) ? char.ToLowerInvariant(c) : '-').ToArray());
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(branchRef))).ToLowerInvariant();
        return (slug.Length == 0 ? "branch" : slug) + "--" + hash[..16] + ".md";
    }
    private static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));
    private static void ValidatePath(string destination)
    {
        // Validate every existing component, including the repository and its ancestors.
        for (string? current = Path.GetFullPath(destination); current is not null; current = Path.GetDirectoryName(current))
        {
            try
            {
                if ((File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0) throw new IOException("Publication through symlinks or junctions is not supported.");
            }
            catch (FileNotFoundException) { }
            catch (DirectoryNotFoundException) { }
        }
        if (Directory.Exists(destination)) throw new IOException("The notes destination is a directory.");
    }
    private static async Task<(string? Text, string? Hash)> Read(string destination, CancellationToken token)
    {
        ValidatePath(destination);
        if (!File.Exists(destination)) return (null, null);
        if (new FileInfo(destination).Length > 2 * 1024 * 1024) throw new IOException("Published notes exceed the 2 MiB limit.");
        var bytes = await File.ReadAllBytesAsync(destination, token);
        return (new UTF8Encoding(false, true).GetString(bytes), Hash(bytes));
    }
    private static async Task<string?> CheckCheckout(string root, string branchRef, string destination, CancellationToken token)
    {
        var status = await new GitStatusReader().ReadAsync(root, token);
        if (status.Availability != GitAvailability.Available || status.IsDetached || "refs/heads/" + status.Branch != branchRef)
            throw new IOException("This notes branch must be checked out to publish or import. Switch branches explicitly, then prepare a new preview.");
        var conflicts = await Git(root, token, "ls-files", "--unmerged", "-z", "--", Path.GetRelativePath(root, destination).Replace('\\', '/'));
        if (conflicts.Length != 0) throw new IOException("The repository notes file has a merge conflict. Resolve it before publishing or importing.");
        return status.HasCommits ? await Git(root, token, "rev-parse", "--verify", "HEAD") : null;
    }
    public async Task<NotesPublicationPreview> PreviewAsync(string repository, string branchRef, BranchNotes notes, CancellationToken token)
    {
        var root = Path.GetFullPath(await Git(repository, token, "rev-parse", "--show-toplevel"));
        var destination = Path.Combine(root, ".companion", "branches", FileName(branchRef));
        var old = await Read(destination, token);
        if (old.Text is not null && NotesMarkdownCodec.Decode(old.Text).BranchRef != branchRef) throw new IOException("Destination belongs to another branch. Existing file preserved.");
        var head = await CheckCheckout(root, branchRef, destination, token);
        var markdown = NotesMarkdownCodec.Encode(branchRef, notes);
        if (Encoding.UTF8.GetByteCount(markdown) > 2 * 1024 * 1024) throw new IOException("Notes exceed the 2 MiB publication limit.");
        return new(root, branchRef, head, destination, markdown, old.Text, old.Hash);
    }
    public async Task PublishAsync(NotesPublicationPreview preview, CancellationToken token)
    {
        await gate.WaitAsync(token);
        try
        {
            var expected = Path.Combine(preview.RepositoryRoot, ".companion", "branches", FileName(preview.BranchRef));
            if (!ProjectPaths.Comparer.Equals(Path.GetFullPath(expected), Path.GetFullPath(preview.Destination))) throw new IOException("Invalid publication destination.");
            if (NotesMarkdownCodec.Decode(preview.Markdown).BranchRef != preview.BranchRef) throw new IOException("Preview branch mismatch.");
            var current = await Read(expected, token);
            if (current.Hash != preview.PreviousHash) throw new IOException("Repository notes changed after preview. Prepare a new preview; nothing was written.");
            var head = await CheckCheckout(preview.RepositoryRoot, preview.BranchRef, expected, token);
            if (head != preview.Head) throw new IOException("Checkout changed after preview. Prepare a new preview; nothing was written.");
            ValidatePath(expected);
            Directory.CreateDirectory(Path.GetDirectoryName(expected)!);
            var temporary = expected + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                await using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough))
                {
                    var bytes = Encoding.UTF8.GetBytes(preview.Markdown);
                    await stream.WriteAsync(bytes, token);
                    await stream.FlushAsync(token);
                    stream.Flush(true);
                }
                ValidatePath(expected);
                current = await Read(expected, token);
                if (current.Hash != preview.PreviousHash || await CheckCheckout(preview.RepositoryRoot, preview.BranchRef, expected, token) != preview.Head)
                    throw new IOException("Repository changed while preparing publication. Refresh the preview.");
                token.ThrowIfCancellationRequested();
                if (preview.PreviousHash is null) File.Move(temporary, expected);
                else File.Replace(temporary, expected, null);
            }
            finally { if (File.Exists(temporary)) File.Delete(temporary); }
        }
        finally { gate.Release(); }
    }
}
