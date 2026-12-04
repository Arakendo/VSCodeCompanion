namespace VSCodeCompanion.Core;

public enum FolderAvailability { Unknown, Available, Missing, Inaccessible }
public sealed record ProjectMetadata(Guid Id, string Path, string? DisplayName = null,
    bool IsFavorite = false, bool IsManual = false, DateTimeOffset? LastOpenedUtc = null);
public sealed record DiscoveredProject(string Path, string[] Technologies, string[] Components,
    bool HasGit, FolderAvailability Availability = FolderAvailability.Available, DateTimeOffset? ScannedUtc = null, DependencyReport? Dependencies = null);
public sealed record LibraryState
{
    public int SchemaVersion { get; init; } = 1;
    public string[] SourceRoots { get; init; } = [@"K:\Source"];
    public string[] Exclusions { get; init; } = [];
    public int DiscoveryDepth { get; init; } = 3;
    public string Theme { get; init; } = "Dark";
    public string UiLanguage { get; init; } = "system";
    public LaunchPreferences Launch { get; init; } = new();
    public Guid[] FavoriteOrder { get; init; } = [];
    public ProjectMetadata[] Projects { get; init; } = [];
}
public sealed record LibraryLoad(LibraryState State, DiscoveredProject[] Cache,
    string? Warning = null, bool CanWrite = true, bool CanRecover = false);
public sealed record ScanResult(DiscoveredProject[] Projects, string[] Warnings, bool Cancelled);
public sealed record ScanProgress(DiscoveredProject Project, int Count);

public interface ILibraryStore
{
    Task<LibraryLoad> LoadAsync();
    Task SaveAsync(LibraryState state);
    Task SaveCacheAsync(DiscoveredProject[] cache);
    Task RecoverBackupAsync();
}
public interface IProjectDiscovery
{
    Task<ScanResult> ScanAsync(LibraryState state, IProgress<ScanProgress>? progress, CancellationToken cancellationToken);
    Task<DiscoveredProject> InspectAsync(string path, CancellationToken cancellationToken);
}

