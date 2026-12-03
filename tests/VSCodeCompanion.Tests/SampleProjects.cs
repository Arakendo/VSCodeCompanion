using VSCodeCompanion.Core;

namespace VSCodeCompanion.Tests;

// Test fixtures only; the desktop app always uses real discovery.
public sealed class SampleProjects
{
    public IReadOnlyList<ProjectEntry> Entries { get; } =
    [
        new(Guid.Parse("f6719b6a-4627-4f81-9b40-17f9af7d7891"), "Ferrite", @"K:\Source\Ferrite",
            ["Rust"], ["Cargo.toml"], new(GitAvailability.Available, "main")),
        new(Guid.Parse("22a3edb1-10e9-4bd2-8ad3-cb257f659752"), "Hangar", @"K:\Source\Hangar",
            ["Node"], ["package.json"], new(GitAvailability.Available, "main", HasTrackedChanges: true, HasUntrackedFiles: true)),
        new(Guid.Parse("59a1b750-0eb8-4ad6-a54c-9731c57db063"), "Tosumu", @"K:\Source\Tosumu",
            ["Rust", ".NET"], ["Cargo.toml", "Database.sln"], new(GitAvailability.Available, "main"), true)
    ];
}


