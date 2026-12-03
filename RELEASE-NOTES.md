# VSCodeCompanion 0.2.1 preview

Adds contrasting icon-and-text dependency badges to project rows, project details,
report summaries and individual package findings. Uses only pinned Lucide icons,
with separate dark/light palettes. Incomplete or empty reports never receive a
green no-findings badge. Validation: 66 tests pass, zero build warnings/errors.

Adds manual .NET dependency-health checks with NuGet.org advisories, direct-package
update availability, clickable advisory details and per-project summaries. Reads
existing assets/lock snapshots without restoring or modifying projects. Network
requests are limited to this explicitly invoked feature. See README for coverage,
data sharing, bounds and snapshot limitations.

0.2.0 validation: 65 automated tests pass; Release builds with zero warnings/errors.
A live check of Companion's resolved snapshots inspected 84 package/component
records, found no known vulnerable packages, and reported four direct packages
with newer stable versions. These are point-in-time feed results, not a guarantee
of safety or upgrade compatibility. Assets schemas 3 and 4 are covered by tests.

The library controls now occupy a compact top toolbar. The large inline warning
area has been replaced by a Logs button and modeless popout window with current
activity, notices, recovery and refreshable stored logs. Native toolbar and log
window rendering were verified in 0.1.1; that release passed 58 tests.

Windows x64, .NET 10, Avalonia 12.2.1. Extract the entire ZIP and launch
`VSCodeCompanion.App.exe`. The application is self-contained and unsigned.
Settings and the library remain under `%LOCALAPPDATA%\VSCodeCompanion` when
the application folder is replaced.

## Included

- Real project discovery, components, search, filters, favorites and display names.
- Atomic local JSON persistence, backups, read-only recovery and folder relocation.
- VS Code/custom editor, terminal and Explorer actions with structured arguments.
- Bounded background Git checks with independent branch and working-tree states.
- Dark/light/system themes, accessible control names and Lucide icons exclusively.
- One-click shutdown that waits for saves and cancels background work; saved projects
  remain launchable during scans.
- Rotating local diagnostics and repeatable folder/ZIP publishing with dependency notices.

## Validation on December 3, 2026

- Release build: zero warnings and errors. Automated tests: 58 passed.
- Recovery tests include malformed JSON shapes and preserved backup restoration.
- Real library: 43 projects discovered under `K:\Source`; no source writes required.
- Published executable loaded `coreclr.dll` and `hostpolicy.dll` from its own folder
  with `DOTNET_ROOT` and `DOTNET_ROOT_X64` pointed to an empty directory and multilevel
  lookup disabled. This was on the development machine, not a clean Windows VM.
- Native UI: Ctrl+F search, project selection, dark/light rendering, settings, opening
  this workspace in VS Code and saving its last-opened time were verified.
- Native close during discovery exited after cancellation without a second click.
- Automated checks also cover process-tree termination, launch quoting, Git states,
  concurrent refreshes, cached launch during discovery and shutdown waiting.

## Remaining validation and known limits

- Clean-machine installation, multiple DPI scales, a full screen-reader pass and
  measured 500-project performance targets remain unverified. This is a usable preview,
  not a claim that every acceptance target has been certified.
- Large repositories can exceed the ten-second Git timeout and show unavailable.
  Git ownership errors remain visible; Companion never changes trust configuration.
- Component inspection is bounded. The real library reports limits for six large
  projects and an access-denied directory beneath TwitchVODService; results remain
  available with warnings. Metadata is retained.
- Second launch exits instead of activating the existing instance.
- Installer, signing, updating, project creation and interactive component paths remain
  deferred. Networking is used only for manual NuGet dependency-health checks; no telemetry is included.
