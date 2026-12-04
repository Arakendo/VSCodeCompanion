using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
namespace VSCodeCompanion.Core;

public sealed record PublishedNotes(string BranchRef, BranchNotes Notes);
public sealed record NotesPublicationPreview(string RepositoryRoot, string BranchRef, string? Head,
    string Destination, string Markdown, string? PreviousText, string? PreviousHash)
{
    public string State => PreviousText is null ? "Private · no repository copy" : PreviousText == Markdown
        ? "Published copy matches · commit state not checked" : "Local notes differ from repository copy";
}
public interface INotesPublicationService
{
    Task<NotesPublicationPreview> PreviewAsync(string repository, string branchRef, BranchNotes notes, CancellationToken token);
    Task PublishAsync(NotesPublicationPreview preview, CancellationToken token);
}
public sealed record NotesImportPreview(NotesPublicationPreview Source, BranchNotes Notes);
public interface INotesImportService
{
    Task<NotesImportPreview> PreviewImportAsync(string repository, string branchRef, CancellationToken token);
    Task<BranchNotes> ValidateImportAsync(NotesImportPreview preview, CancellationToken token);
}
public interface IBranchNotesImportStore
{
    // Compare with the saved local baseline, retain a durable recovery copy, then replace atomically.
    Task<string> ImportAsync(Guid project, string branch, BranchNotes expected, BranchNotes imported);
}
public static class NotesMarkdownCodec
{
    private sealed record Header(int Version, string BranchRef);
    private const string Prefix = "<!-- vscodecompanion-notes: ";
    public static string Encode(string branchRef, BranchNotes notes)
    {
        var result = new StringBuilder(Prefix).Append(JsonSerializer.Serialize(new Header(1, branchRef))).Append(" -->\n\n# Branch notes\n\n## Scratchpad\n\n");
        result.Append(notes.Scratchpad.Replace("\r\n", "\n")).Append("\n\n## Tasks\n\n");
        foreach (var task in notes.Tasks)
        {
            result.Append("<!-- task: ").Append(task.Id).Append(" -->\n- [").Append(task.Done ? 'x' : ' ').Append("] ");
            result.Append(task.Text.Replace("\r\n", "\n").Replace("\n", "\n  ")).Append('\n');
        }
        return result.ToString();
    }
    public static PublishedNotes Decode(string markdown)
    {
        var text = markdown.Replace("\r\n", "\n");
        var end = text.IndexOf('\n');
        if (end < 0 || !text.StartsWith(Prefix, StringComparison.Ordinal) || !text[..end].EndsWith(" -->", StringComparison.Ordinal))
            throw new FormatException("This is not a Companion notes document. Existing file was preserved.");
        var header = JsonSerializer.Deserialize<Header>(text[Prefix.Length..(end - 4)]);
        if (header is null || header.Version != 1 || string.IsNullOrEmpty(header.BranchRef) || !header.BranchRef.StartsWith("refs/heads/", StringComparison.Ordinal)) throw new FormatException("Unsupported notes metadata.");
        const string startMarker = "\n## Scratchpad\n\n";
        const string tasksMarker = "\n\n## Tasks\n\n";
        var start = text.IndexOf(startMarker, end, StringComparison.Ordinal);
        var tasksStart = text.LastIndexOf(tasksMarker, StringComparison.Ordinal);
        if (start < 0 || tasksStart < start + startMarker.Length) throw new FormatException("Missing notes sections.");
        var tasks = new List<BranchTask>();
        var lines = text[(tasksStart + tasksMarker.Length)..].Split('\n');
        for (var i = 0; i < lines.Length;)
        {
            if (i == lines.Length - 1 && lines[i].Length == 0) break;
            var match = Regex.Match(lines[i++], @"^<!-- task: ([0-9a-fA-F-]{36}) -->$");
            if (!match.Success || !Guid.TryParse(match.Groups[1].Value, out var id) || i >= lines.Length) throw new FormatException("Invalid task metadata.");
            var line = lines[i++];
            if (line.Length < 6 || !line.StartsWith("- [", StringComparison.Ordinal) || line[4..6] != "] " || line[3] is not ('x' or 'X' or ' ')) throw new FormatException("Invalid Markdown task.");
            var body = new StringBuilder(line[6..]);
            while (i < lines.Length && lines[i].StartsWith("  ", StringComparison.Ordinal)) body.Append('\n').Append(lines[i++][2..]);
            tasks.Add(new(id, body.ToString(), line[3] != ' '));
        }
        if (tasks.Select(t => t.Id).Distinct().Count() != tasks.Count) throw new FormatException("Duplicate task identities.");
        return new(header.BranchRef, new(text[(start + startMarker.Length)..tasksStart], tasks.ToArray()));
    }
}
