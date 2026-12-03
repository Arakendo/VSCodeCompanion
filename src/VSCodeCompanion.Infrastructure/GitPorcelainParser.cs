using VSCodeCompanion.Core;

namespace VSCodeCompanion.Infrastructure;

public static class GitPorcelainParser
{
    public static GitStatus Parse(string output) => ParseDetails(output).Status;
    public static (GitStatus Status, GitChange[] Changes) ParseDetails(string output)
    {
        if (!output.EndsWith('\0')) throw new FormatException("Truncated Git status output.");
        var records = output.Split('\0');
        string? branch = null;
        var hasOid = false;
        var hasCommits = true;
        var tracked = false;
        var untracked = false;
        var conflicts = false;
        var changes = new List<GitChange>();
        int staged = 0, modified = 0, untrackedCount = 0, conflictCount = 0;
        string? upstream = null;
        int? ahead = null, behind = null;
        for (var i = 0; i < records.Length - 1; i++)
        {
            var record = records[i];
            if (record.StartsWith("# branch.head ", StringComparison.Ordinal))
                branch = record[14..];
            else if (record.StartsWith("# branch.oid ", StringComparison.Ordinal))
            {
                hasOid = true;
                hasCommits = record[13..] != "(initial)";
            }
            else if (record.StartsWith("# branch.upstream ", StringComparison.Ordinal)) upstream = record[18..];
            else if (record.StartsWith("# branch.ab ", StringComparison.Ordinal))
            {
                var counts = record[12..].Split(' ');
                if (counts.Length != 2 || !counts[0].StartsWith('+') || !counts[1].StartsWith('-')) throw new FormatException("Malformed upstream counts.");
                if (counts[0] != "+?" && counts[1] != "-?")
                {
                    if (!int.TryParse(counts[0][1..], out var a) || !int.TryParse(counts[1][1..], out var b) || a < 0 || b < 0) throw new FormatException("Invalid upstream counts.");
                    ahead = a; behind = b;
                }
            }
            else if (record.StartsWith("# ", StringComparison.Ordinal)) { } // Future headers are permitted.
            else if (record.StartsWith("? ", StringComparison.Ordinal))
            {
                if (record.Length <= 2) throw new FormatException("Missing untracked path.");
                untracked = true; untrackedCount++;
                changes.Add(new(record[2..], null, ".", ".", false, true));
            }
            else if (record.StartsWith("! ", StringComparison.Ordinal)) { }
            else if (record.StartsWith("1 ", StringComparison.Ordinal) || record.StartsWith("2 ", StringComparison.Ordinal) ||
                     record.StartsWith("u ", StringComparison.Ordinal))
            {
                var fields = record.Split(' ', record[0] switch { '1' => 9, '2' => 10, _ => 11 });
                var expected = record[0] switch { '1' => 9, '2' => 10, _ => 11 };
                if (fields.Length != expected || fields[1].Length != 2 || fields[2].Length != 4)
                    throw new FormatException("Malformed Git status record.");
                tracked |= fields[1] != "..";
                conflicts |= record[0] == 'u';
                if (record[0] == 'u') conflictCount++;
                else
                {
                    if (fields[1][0] != '.') staged++;
                    if (fields[1][1] != '.' || fields[2] is ['S', _, 'M', _] or ['S', _, _, 'U']) modified++;
                }
                // Submodule flags: commit changed, tracked modifications, untracked content.
                if (fields[2][0] == 'S')
                {
                    tracked |= fields[2][1] == 'C' || fields[2][2] == 'M';
                    untracked |= fields[2][3] == 'U';
                }
                string? original = null;
                if (record[0] == '2')
                {
                    // The old filename is a separate NUL-delimited record, never a status record.
                    if (++i >= records.Length - 1 || records[i].Length == 0)
                        throw new FormatException("Missing rename source path.");
                    original = records[i];
                }
                if (fields[^1].Length == 0) throw new FormatException("Missing changed path.");
                changes.Add(new(fields[^1], original, fields[1][0].ToString(), fields[1][1].ToString(), record[0] == 'u', false));
            }
            else throw new FormatException("Unrecognized Git status record.");
        }
        if (string.IsNullOrEmpty(branch) || !hasOid) throw new FormatException("Missing Git branch headers.");
        return (new(GitAvailability.Available, branch == "(detached)" ? null : branch,
            branch == "(detached)", hasCommits, tracked, untracked, conflicts,
            StagedCount: staged, ModifiedCount: modified, UntrackedCount: untrackedCount, ConflictCount: conflictCount,
            Upstream: upstream, Ahead: ahead, Behind: behind), changes.ToArray());
    }
}

