using System.Globalization;
using Avalonia.Data.Converters;
using VSCodeCompanion.Core;

namespace VSCodeCompanion.App.Localization;

public static class DependencyLabels
{
    public static string Summary(DependencyReport report) => !report.Supported ? Loc.Get("Dependency.Unsupported") :
        Loc.Format("Dependency.Vulnerable", report.VulnerablePackages) + " · " + Loc.Format("Dependency.Updates", report.Updates) +
        (report.IsIncomplete ? " · " + Loc.Get("Dependency.Incomplete") : "");
}

public sealed class DependencyLabelConverter : IValueConverter, IMultiValueConverter
{
    public object Convert(IList<object?> values, Type targetType, object? parameter, CultureInfo culture) => Convert(values.FirstOrDefault(), targetType, parameter, culture);
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => (value, parameter) switch
    {
        (DependencyReport report, "Vulnerabilities") => Loc.Format("Dependency.Vulnerable", report.VulnerablePackages),
        (DependencyReport report, "Updates") => Loc.Format("Dependency.Updates", report.Updates),
        (DependencyReport report, "Coverage") => Loc.Get(report.Supported ? "Dependency.Incomplete" : "Dependency.Unsupported"),
        (bool direct, "Relation") => Loc.Get(direct ? "Dependency.Direct" : "Dependency.Transitive"),
        (string severity, "Severity") => severity.ToLowerInvariant() switch
        {
            "critical" => Loc.Get("Dependency.Critical"), "high" => Loc.Get("Dependency.High"),
            "moderate" => Loc.Get("Dependency.Moderate"), "low" => Loc.Get("Dependency.Low"),
            "unknown" => Loc.Get("Dependency.Unknown"), _ => severity
        },
        _ => value?.ToString() ?? ""
    };
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}
