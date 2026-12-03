namespace VSCodeCompanion.Core;

public static class ProjectPaths
{
    public static StringComparer Comparer { get; } = StringComparer.OrdinalIgnoreCase;
    public static string Normalize(string path)
    {
        if (!System.IO.Path.IsPathFullyQualified(path))
            throw new ArgumentException("Use an absolute folder path.");
        return System.IO.Path.TrimEndingDirectorySeparator(System.IO.Path.GetFullPath(path));
    }
    public static bool Contains(string parent, string child) =>
        Comparer.Equals(parent, child) || child.StartsWith(
            System.IO.Path.EndsInDirectorySeparator(parent) ? parent : parent + System.IO.Path.DirectorySeparatorChar,
            StringComparison.OrdinalIgnoreCase);

    public static string[] Collapse(IEnumerable<string> paths)
    {
        var roots = paths.Select(Normalize).Distinct(Comparer).OrderBy(p => p.Length).ThenBy(p => p, Comparer).ToArray();
        return roots.Where(path => !roots.Any(other => !Comparer.Equals(other, path) && Contains(other, path))).ToArray();
    }
}

