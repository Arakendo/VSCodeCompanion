using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using NuGet.Versioning;
using VSCodeCompanion.Core;

namespace VSCodeCompanion.Infrastructure;

public sealed class NuGetHealthReader(HttpClient http) : IDependencyHealthReader
{
    private readonly SemaphoreSlim gate = new(1, 1);
    private readonly Dictionary<string, (DateTimeOffset Time, string Json)> cache = new();

    public async Task<DependencyReport> CheckAsync(ProjectEntry project, CancellationToken cancellationToken)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(TimeSpan.FromMinutes(2));
        var token = deadline.Token;
        await gate.WaitAsync(token);
        try
        {
            var snapshot = await new NuGetSnapshotReader().ReadAsync(project, token);
            var warnings = snapshot.Warnings.ToList();
            if (snapshot.Packages.Length == 0) return new(DateTimeOffset.UtcNow, [], warnings.ToArray());
            var findings = new List<DependencyFinding>();
            using var index = await FetchAsync("https://api.nuget.org/v3/index.json", token);
            var resources = index.RootElement.GetProperty("resources").EnumerateArray().ToArray();
            string Resource(string type) => resources.First(r => r.GetProperty("@type").GetString() == type).GetProperty("@id").GetString()!;
            var advisories = new Dictionary<string, List<(VersionRange Range, PackageAdvisory Advisory)>>(StringComparer.OrdinalIgnoreCase);
            try
            {
                using var pages = await FetchAsync(Resource("VulnerabilityInfo/6.7.0"), token);
                if (pages.RootElement.GetArrayLength() is < 1 or > 16) throw new JsonException("Invalid vulnerability index.");
                foreach (var page in pages.RootElement.EnumerateArray())
                {
                    using var data = await FetchAsync(page.GetProperty("@id").GetString()!, token);
                    if (data.RootElement.ValueKind == JsonValueKind.Array && data.RootElement.GetArrayLength() == 0) continue;
                    foreach (var package in data.RootElement.EnumerateObject())
                    {
                        if (!advisories.TryGetValue(package.Name, out var list)) advisories[package.Name] = list = [];
                        foreach (var item in package.Value.EnumerateArray())
                        {
                            var severity = item.GetProperty("severity").GetInt32();
                            if (severity is < 0 or > 3) throw new JsonException("Invalid advisory severity.");
                            list.Add((VersionRange.Parse(item.GetProperty("versions").GetString()!),
                                new(new[] { "Low", "Moderate", "High", "Critical" }[severity], item.GetProperty("url").GetString()!)));
                        }
                    }
                }
            }
            catch (Exception ex) when (Recoverable(ex)) { warnings.Add($"Vulnerability coverage incomplete: {ex.Message}"); }

            var versions = new Dictionary<string, NuGetVersion?>(StringComparer.OrdinalIgnoreCase);
            var baseAddress = Resource("PackageBaseAddress/3.0.0").TrimEnd('/');
            foreach (var package in snapshot.Packages)
            {
                token.ThrowIfCancellationRequested();
                if (!NuGetVersion.TryParse(package.Version, out var current) || !Regex.IsMatch(package.Id, @"\A[A-Za-z0-9_.-]{1,100}\z"))
                { warnings.Add($"Invalid package identity: {package.Id}"); continue; }
                NuGetVersion? latest = null;
                if (package.Direct)
                {
                    if (!versions.TryGetValue(package.Id, out latest))
                    {
                        try
                        {
                            using var data = await FetchAsync($"{baseAddress}/{package.Id.ToLowerInvariant()}/index.json", token);
                            latest = data.RootElement.GetProperty("versions").EnumerateArray()
                                .Select(v => NuGetVersion.Parse(v.GetString()!)).Where(v => !v.IsPrerelease).OrderDescending().FirstOrDefault();
                            if (latest is null) warnings.Add($"{package.Id}: no stable versions found on NuGet.org.");
                        }
                        catch (Exception ex) when (Recoverable(ex)) { warnings.Add($"{package.Id}: update check unavailable ({ex.Message})."); }
                        versions[package.Id] = latest;
                    }
                }
                var hits = advisories.GetValueOrDefault(package.Id)?.Where(a => a.Range.Satisfies(current)).Select(a => a.Advisory).Distinct().ToArray() ?? [];
                findings.Add(new(package.Id, package.Version, package.Direct, package.Component,
                    latest is not null && latest > current ? latest.ToNormalizedString() : null, hits));
            }
            return new(DateTimeOffset.UtcNow, findings.OrderByDescending(f => f.Advisories.Length).ThenByDescending(f => f.LatestVersion is not null).ThenBy(f => f.Id).ToArray(), warnings.Distinct().ToArray());
        }
        finally { gate.Release(); }
    }

    private static bool Recoverable(Exception ex) => ex is HttpRequestException or IOException or JsonException or FormatException or InvalidOperationException or KeyNotFoundException;

    private async Task<JsonDocument> FetchAsync(string url, CancellationToken token)
    {
        var uri = new Uri(url);
        if (uri.Scheme != "https" || uri.Host != "api.nuget.org" || !uri.IsDefaultPort || !string.IsNullOrEmpty(uri.UserInfo))
            throw new IOException("Unexpected NuGet.org endpoint.");
        if (cache.TryGetValue(url, out var saved) && DateTimeOffset.UtcNow - saved.Time < TimeSpan.FromMinutes(30))
            return JsonDocument.Parse(saved.Json);
        using var response = await http.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, token);
        response.EnsureSuccessStatusCode();
        const int limit = 16 * 1024 * 1024;
        if (response.Content.Headers.ContentLength > limit) throw new IOException("NuGet response exceeds 16 MiB.");
        await using var stream = await response.Content.ReadAsStreamAsync(token);
        using var memory = new MemoryStream();
        var buffer = new byte[16384];
        int count;
        while ((count = await stream.ReadAsync(buffer, token)) > 0)
        {
            if (memory.Length + count > limit) throw new IOException("NuGet response exceeds 16 MiB.");
            memory.Write(buffer, 0, count);
        }
        var json = System.Text.Encoding.UTF8.GetString(memory.ToArray());
        var result = JsonDocument.Parse(json);
        if (cache.Count >= 256) cache.Clear();
        cache[url] = (DateTimeOffset.UtcNow, json);
        return result;
    }
}
