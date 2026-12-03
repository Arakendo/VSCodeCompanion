using VSCodeCompanion.Core;

namespace VSCodeCompanion.Infrastructure;

public static class GitPorcelainParser
{
    public static GitStatus Parse(string output)
    {
        if (!output.EndsWith('\0')) throw new FormatException("Truncated Git status output.");
        var records = output.Split('\0');
        string? branch = null;
        var hasOid = false;
        var hasCommits = true;
        var tracked = false;
        var untracked = false;
        var conflicts = false;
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
            else if (record.StartsWith("# ", StringComparison.Ordinal)) { } // Future headers are permitted.
            else if (record.StartsWith("? ", StringComparison.Ordinal)) untracked = true;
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
                // Submodule flags: commit changed, tracked modifications, untracked content.
                if (fields[2][0] == 'S')
                {
                    tracked |= fields[2][1] == 'C' || fields[2][2] == 'M';
                    untracked |= fields[2][3] == 'U';
                }
                if (record[0] == '2')
                {
                    // The old filename is a separate NUL-delimited record, never a status record.
                    if (++i >= records.Length - 1 || records[i].Length == 0)
                        throw new FormatException("Missing rename source path.");
                }
            }
            else throw new FormatException("Unrecognized Git status record.");
        }
        if (string.IsNullOrEmpty(branch) || !hasOid) throw new FormatException("Missing Git branch headers.");
        return new(GitAvailability.Available, branch == "(detached)" ? null : branch,
            branch == "(detached)", hasCommits, tracked, untracked, conflicts);
    }
}

