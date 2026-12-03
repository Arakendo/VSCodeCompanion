namespace VSCodeCompanion.Core;

public sealed record ProjectEntry(
    Guid Id,
    string Name,
    string DirectoryPath,
    IReadOnlyList<string> Technologies,
    IReadOnlyList<string> Components,
    GitStatus Git,
    bool IsFavorite = false,
    FolderAvailability Availability = FolderAvailability.Available,
    DateTimeOffset? ScannedUtc = null,
    DateTimeOffset? LastOpenedUtc = null);

public enum GitAvailability { NotRepository, Checking, Available, Unavailable }

// Branch state and working-tree changes can coexist.
public sealed record GitStatus(
    GitAvailability Availability,
    string? Branch = null,
    bool IsDetached = false,
    bool HasCommits = true,
    bool HasTrackedChanges = false,
    bool HasUntrackedFiles = false,
    bool HasConflicts = false,
    DateTimeOffset? CheckedUtc = null,
    string? Error = null, int StagedCount = 0, int ModifiedCount = 0,
    int UntrackedCount = 0, int ConflictCount = 0, string? Upstream = null,
    int? Ahead = null, int? Behind = null);

