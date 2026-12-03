using System.Net;
using System.Text.Json;
using VSCodeCompanion.Core;
using VSCodeCompanion.Infrastructure;
using Xunit;

namespace VSCodeCompanion.Tests;

public class DependencyHealthTests
{
    [Fact]
    public void HealthBadgesKeepConcurrentStatesAndNeverMarkIncompleteReportsClear()
    {
        var finding = new DependencyFinding("Example", "1.0.0", true, "App.csproj", "2.0.0", [new("High", "https://github.com/advisories/example")]);
        var report = new DependencyReport(DateTimeOffset.UtcNow, [finding], ["Another component could not be checked."]);
        Assert.True(report.HasVulnerabilities);
        Assert.True(report.HasUpdates);
        Assert.True(report.IsIncomplete);
        Assert.False(report.IsClear);
        var clear = report with { Packages = [finding with { LatestVersion = null, Advisories = [] }], Warnings = [] };
        Assert.True(clear.IsClear);
        Assert.False((clear with { Warnings = ["Missing snapshot"] }).IsClear);
        Assert.False((clear with { Packages = [] }).IsClear);
    }
    private static ProjectEntry Project(TestDirectory folder) => new(Guid.NewGuid(), "Fixture", folder.Root, [".NET"], ["App.csproj"], new(GitAvailability.NotRepository));
    private static void Snapshot(TestDirectory folder)
    {
        folder.File("App.csproj", "<Project />");
        folder.File("packages.lock.json", """
            {"version":1,"dependencies":{"net10.0":{
              "Direct.Package":{"type":"Direct","resolved":"2.0.0"},
              "Transitive.Package":{"type":"Transitive","resolved":"1.5.0"},
              "ProjectReference":{"type":"Project"}}}}
            """);
    }

    [Fact]
    public async Task MatchesTransitiveAdvisoriesAndUsesStableSemanticVersionsAndCache()
    {
        using var folder = new TestDirectory();
        Snapshot(folder);
        var handler = new FeedHandler();
        using var client = new HttpClient(handler);
        var reader = new NuGetHealthReader(client);
        var report = await reader.CheckAsync(Project(folder), TestContext.Current.CancellationToken);
        Assert.Empty(report.Warnings);
        Assert.Equal(1, report.VulnerablePackages);
        Assert.Equal(1, report.Updates);
        Assert.Equal("10.0.0", report.Packages.Single(p => p.Direct).LatestVersion);
        var transitive = report.Packages.Single(p => !p.Direct);
        Assert.Null(transitive.LatestVersion);
        Assert.Equal("High", Assert.Single(transitive.Advisories).Severity);
        Assert.DoesNotContain(handler.Requests, uri => uri.Contains("transitive.package/index"));
        var count = handler.Requests.Count;
        await reader.CheckAsync(Project(folder), TestContext.Current.CancellationToken);
        Assert.Equal(count, handler.Requests.Count);
    }

    [Fact]
    public async Task MalformedAdvisoryFeedIsIncompleteWhileUpdatesStillWork()
    {
        using var folder = new TestDirectory(); Snapshot(folder);
        using var client = new HttpClient(new FeedHandler { MalformedAdvisories = true });
        var report = await new NuGetHealthReader(client).CheckAsync(Project(folder), TestContext.Current.CancellationToken);
        Assert.Contains(report.Warnings, w => w.Contains("Vulnerability coverage incomplete"));
        Assert.Contains("Incomplete", report.Summary);
        Assert.Equal(1, report.Updates);
    }

    [Fact]
    public async Task MissingSnapshotDoesNotMakeNetworkRequestsOrModifyProject()
    {
        using var folder = new TestDirectory(); folder.File("App.csproj", "<Project />");
        var handler = new FeedHandler(); using var client = new HttpClient(handler);
        var report = await new NuGetHealthReader(client).CheckAsync(Project(folder), TestContext.Current.CancellationToken);
        Assert.NotEmpty(report.Warnings);
        Assert.Empty(handler.Requests);
        Assert.Single(Directory.GetFiles(folder.Root));
    }

    [Fact]
    public async Task NewerProjectInputsAreFlaggedStale()
    {
        using var folder = new TestDirectory(); Snapshot(folder);
        File.SetLastWriteTimeUtc(Path.Combine(folder.Root, "App.csproj"), DateTime.UtcNow.AddMinutes(1));
        var snapshot = await new NuGetSnapshotReader().ReadAsync(Project(folder), TestContext.Current.CancellationToken);
        Assert.Contains(snapshot.Warnings, w => w.Contains("may be stale"));
    }

    [Theory]
    [InlineData(3)]
    [InlineData(4)]
    public void AssetsIgnoreProjectReferencesAndKeepDirectness(int schema)
    {
        using var json = JsonDocument.Parse(("""
            {"version":SCHEMA,"project":{"frameworks":{"net10.0":{"dependencies":{"A":{}}}}},
             "libraries":{"A/1.0.0":{"type":"package"},"B/2.0.0":{"type":"package"},"C/1.0.0":{"type":"project"}}}
            """).Replace("SCHEMA", schema.ToString()));
        var packages = NuGetSnapshotReader.ReadAssets(json.RootElement, "App.csproj");
        Assert.Equal(2, packages.Length);
        Assert.True(packages.Single(p => p.Id == "A").Direct);
        Assert.False(packages.Single(p => p.Id == "B").Direct);
    }

    [Fact]
    public async Task CancelledCheckDoesNotPublishAReport()
    {
        using var folder = new TestDirectory(); Snapshot(folder);
        using var client = new HttpClient(new FeedHandler());
        using var cancellation = new CancellationTokenSource(); cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => new NuGetHealthReader(client).CheckAsync(Project(folder), cancellation.Token));
    }

    private sealed class FeedHandler : HttpMessageHandler
    {
        public bool MalformedAdvisories { get; init; }
        public List<string> Requests { get; } = [];
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var path = request.RequestUri!.AbsolutePath;
            Requests.Add(path);
            var json = path switch
            {
                "/v3/index.json" => """{"resources":[{"@type":"VulnerabilityInfo/6.7.0","@id":"https://api.nuget.org/advisories"},{"@type":"PackageBaseAddress/3.0.0","@id":"https://api.nuget.org/packages/"}]}""",
                "/advisories" => """[{"@id":"https://api.nuget.org/page"}]""",
                "/page" => MalformedAdvisories ? "{}INVALID" : """{"transitive.package":[{"severity":2,"url":"https://github.com/advisories/fixture","versions":"[1.0.0,2.0.0)"}],"direct.package":[{"severity":3,"url":"https://github.com/advisories/excluded-boundary","versions":"(,2.0.0)"}]}""",
                "/packages/direct.package/index.json" => """{"versions":["2.0.0","3.0.0","10.0.0","11.0.0-preview.1"]}""",
                _ => throw new InvalidOperationException($"Unexpected request {path}")
            };
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json) });
        }
    }
}
