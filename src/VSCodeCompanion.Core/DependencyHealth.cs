namespace VSCodeCompanion.Core;

public sealed record ResolvedPackage(string Id, string Version, bool Direct, string Component);
public sealed record PackageAdvisory(string Severity, string Url);
public sealed record DependencyFinding(string Id, string Version, bool Direct, string Component,
    string? LatestVersion, PackageAdvisory[] Advisories)
{
    public string Relation => Direct ? "Direct" : "Transitive";
    public bool HasUpdate => LatestVersion is not null;
    public bool HasVulnerabilities => Advisories.Length > 0;
    public string UpdateLabel => LatestVersion is null ? "—" : LatestVersion;
    public string AdvisoryLabel => string.Join(Environment.NewLine, Advisories.Select(a => $"{a.Severity}: {a.Url}"));
}
public sealed record DependencyReport(DateTimeOffset CheckedUtc, DependencyFinding[] Packages, string[] Warnings, bool Supported = true)
{
    public int VulnerablePackages => Packages.Where(p => p.Advisories.Length > 0).Select(p => (p.Id.ToLowerInvariant(), p.Version)).Distinct().Count();
    public int Updates => Packages.Where(p => p.LatestVersion is not null).Select(p => p.Id.ToLowerInvariant()).Distinct().Count();
    public bool HasVulnerabilities => VulnerablePackages > 0;
    public bool HasUpdates => Updates > 0;
    public bool IsIncomplete => Warnings.Length > 0;
    public string CoverageLabel => Supported ? "Incomplete" : "Not supported";
    public bool IsClear => Supported && Packages.Length > 0 && !HasVulnerabilities && !HasUpdates && !IsIncomplete;
    public string VulnerabilityLabel => $"{VulnerablePackages} vulnerable";
    public string UpdateLabel => $"{Updates} updates";
    public string Summary => !Supported ? "Not supported" : $"{VulnerablePackages} vulnerable · {Updates} updates" + (Warnings.Length > 0 ? " · Incomplete" : "");
}
public interface IDependencyHealthReader
{
    Task<DependencyReport> CheckAsync(ProjectEntry project, CancellationToken cancellationToken);
}
