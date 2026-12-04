using System.Globalization;
using Avalonia.Data.Converters;
using VSCodeCompanion.Core;

namespace VSCodeCompanion.App.Localization;

public static class GitLabels
{
    public static string Sync(GitStatus status) => status.IsDetached ? Loc.Get("Overview.Detached") :
        status.Upstream is null ? Loc.Get("Overview.NoUpstream") :
        status.Ahead is { } ahead && status.Behind is { } behind ? Loc.Format("Overview.Sync", status.Upstream, ahead, behind) :
        Loc.Format("Overview.SyncUnavailable", status.Upstream);
    public static string Change(GitChange change) => change.IsConflict ? Loc.Get("Change.Conflict") : change.IsUntracked ? Loc.Get("Option.Untracked") :
        Loc.Format("Change.States", State(change.IndexStatus), State(change.WorktreeStatus));
    private static string State(string code) => code switch
    {
        "." => Loc.Get("Change.Unchanged"), "M" => Loc.Get("Change.Modified"), "A" => Loc.Get("Change.Added"),
        "D" => Loc.Get("Change.Deleted"), "R" => Loc.Get("Change.Renamed"), "C" => Loc.Get("Change.Copied"),
        "T" => Loc.Get("Change.Type"), _ => code
    };
}

public sealed class GitLabelConverter : IValueConverter, IMultiValueConverter
{
    public object Convert(IList<object?> values, Type targetType, object? parameter, CultureInfo culture) => Convert(values.FirstOrDefault(), targetType, parameter, culture);
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => value switch
    {
        GitChange change => GitLabels.Change(change),
        GitTreeEntry entry => entry.IsDirectory ? entry.Name + "/" : entry.Type == "commit" ? Loc.Format("Files.Submodule", entry.Name) :
            entry.Mode == "120000" ? Loc.Format("Files.Symlink", entry.Name) : entry.Name,
        _ => value?.ToString() ?? ""
    };
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}
