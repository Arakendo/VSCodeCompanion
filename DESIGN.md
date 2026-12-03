# VSCodeCompanion Design Draft

Status: Draft for review  
Date: December 3, 2026  
Proposed stack: C#, .NET 10, Avalonia UI, CommunityToolkit.Mvvm

## Purpose

VSCodeCompanion is a desktop library for finding and opening local code projects. Inspired by VRChat Creator Companion's project management workflow, it brings projects, their development tools, and useful status into one place.

The first release focuses on projects under `K:\Source` on Windows. It supports mixed repositories containing .NET, Rust, Node, Python, or other code without requiring a common build system. VS Code is the default editor, with a configurable executable for other editors.

The main experience is simple: launch the app, find a project, see its location and Git status, and open it in the right tool.

## Scope

### First release

- Discover projects under configured source folders, initially `K:\Source`.
- Add an individual project folder manually, including folders outside a source folder.
- Search by project name, path, and detected technology.
- Filter favorites, technology, and Git state; sort by name or last opened.
- Show Git branch and whether the working tree has changes.
- Open a project in VS Code, a terminal, or Explorer.
- Persist favorites, display names, source folders, exclusions, and launch preferences.
- Handle missing folders, unavailable tools, and scan errors without losing library entries.

### Deferred features

Creating projects from templates, cloning repositories, running build tasks, installing SDKs, managing package versions, and Git write operations are outside the first release. These can follow once discovery and launching are reliable. Cloud sync, accounts, and an extension marketplace are also deferred.

## Project model

A library entry represents a folder the user opens as a working unit. Normally this is a repository root. Multiple solution files, packages, or languages inside that repository become components of the entry instead of separate automatic entries.

For example, `Tosumu` contains both a Cargo manifest and a .NET solution at its root. It should appear once with Rust and .NET badges. A folder without recognized manifests can still be added and opened.

Manually adding a nested folder creates an intentional separate entry. Distinct Git worktrees remain separate entries because each has its own working directory. A `.git` file must be recognized as well as a `.git` directory.

## User experience

### Main window

Use a three-part layout: navigation sidebar, project list, and selected-project details. Start with a dark theme and support the system theme. Prioritize readable paths, keyboard access, and clear focus indicators.

```text
+----------------+--------------------------------+-------------------------+
| Companion      | Search projects...             | Selected project        |
|                | [Add Project] [Refresh]        | Full path               |
| All Projects   |                                | Technology badges       |
| Favorites      | Name       Type    Git         |                         |
|                | Ferrite    Rust    main        | Git branch and changes  |
| Source Folders | Hangar     Node    Modified    | Detected components     |
| K:\Source      | Tosumu     Mixed   Clean       |                         |
|                |                                | [Open in VS Code]       |
| Settings       | Scan status                    | [Terminal] [Explorer]   |
+----------------+--------------------------------+-------------------------+
```

The list shows name, technology badges, Git summary, and favorite state. The details panel adds the full path, last opened time, detected component paths, and status freshness. Long paths can be copied and remain accessible when visually truncated.

Git states distinguish clean, modified, untracked files, detached HEAD, no commits, not a repository, unavailable, and checking. Color supplements text rather than replacing it. A failed Git check never appears as a clean repository.

### First launch and discovery

On first launch, offer `K:\Source` as the initial source folder. If it exists, display the library and begin discovery in the background. If it is unavailable, show an empty state with Choose Source Folder and Add Project actions.

Show discovered entries incrementally. A small status area reports scan progress and skipped folders; errors do not block unrelated results.

### Opening a project

Selecting a project reveals its details. The primary action opens the project directory in the configured editor. Terminal and Explorer actions open the same directory. Record last opened only after the launch request succeeds; process creation does not guarantee that the editor finished loading.

If an executable is missing, explain which tool could not be found and link to its setting. If the project directory is missing, offer Locate Folder and Remove from Library. Removing an entry never deletes its files.

### Library management

Users can favorite and rename an entry without changing its folder. Removing an automatically discovered entry adds an exclusion so it does not return on the next scan. Removing a manually added entry removes its registration; if it also lies inside a source folder, offer the same exclusion behavior.

Settings provide source folders, ignored paths, discovery depth, editor executable, terminal selection, and appearance. The initial terminal choices are Windows Terminal when available and PowerShell as a fallback.

## Discovery behavior

Discovery must avoid traversing every dependency and build output under `K:\Source`.

1. Normalize source folder paths and collapse overlapping scan roots.
2. Inspect each root itself, then its child directories in deterministic order.
3. A Git marker or recognized project manifest establishes a project boundary. Create one entry and stop automatic project discovery below that boundary.
4. In grouping folders with no markers, continue to a configurable depth, initially three levels below the source root.
5. Inspect components inside each discovered project separately, initially to a depth of three, with a directory budget and cancellation. Component inspection does not create extra entries.
6. Skip dependency, metadata, and generated folders such as `.git`, `node_modules`, `bin`, `obj`, `target`, `.venv`, and `__pycache__`. Skip directory links and junctions during automatic traversal to avoid loops and unexpected traversal outside a root.
7. Merge results with saved metadata using normalized absolute paths and Windows case-insensitive comparison.

Overlapping roots and manual registration must not produce duplicate entries. A manually added link path that aliases another path may require user correction in the first release; full filesystem identity resolution is deferred.

| Technology | Initial detection markers |
|---|---|
| .NET | `*.sln`, `*.slnx`, `*.csproj`, `*.fsproj`, `*.vbproj` |
| Rust | `Cargo.toml` |
| Node | `package.json` |
| Python | `pyproject.toml`, `requirements.txt`, `setup.py` |
| C and C++ | `CMakeLists.txt`, `*.vcxproj` |
| Other | Git marker or manual addition |

Detection reads file names and, where useful, bounded manifest content. It never evaluates MSBuild files, imports Python modules, restores packages, or executes repository scripts. A `.code-workspace` file can be listed as a component; choosing it as an editor launch target is deferred.

An inaccessible folder produces a warning. A partial or cancelled scan must not remove entries. Previously known entries whose paths disappear remain visible as missing until the user resolves or removes them.

## Application architecture

Keep UI, application logic, and operating-system integration separate while avoiding a general plugin framework in the first release.

```text
src/
  VSCodeCompanion.App/             Avalonia views, view models, composition
  VSCodeCompanion.Core/            Models, discovery rules, service contracts
  VSCodeCompanion.Infrastructure/  Filesystem, Git, process launch, JSON storage
tests/
  VSCodeCompanion.Tests/           Discovery, persistence, Git integration tests
```

The App project references Core and Infrastructure. Infrastructure references Core. Core has no Avalonia dependency. Register services at application startup through dependency injection.

| Service | Responsibility |
|---|---|
| ProjectDiscoveryService | Scan roots and detect project components |
| ProjectLibraryService | Merge discoveries with saved metadata and exclusions |
| GitStatusService | Read branch and working-tree information |
| ProjectLauncher | Open editor, terminal, and file manager |
| SettingsStore | Load, migrate, and save durable state |

Use CommunityToolkit.Mvvm for observable view models and asynchronous commands. Enable compiled XAML bindings. Views handle presentation and focus; view models coordinate services without performing direct filesystem or process operations.

## Background work and Git

Render saved library entries before refreshing them. Run directory inspection and Git checks off the UI thread, publishing batched results to the UI dispatcher. Cancel superseded scans and prevent older results from overwriting a newer refresh.

Use the installed Git executable through structured process arguments. Read status with a machine-readable, NUL-delimited format, such as `git status --porcelain=v2 --branch -z`, and disable optional locks. Git checks do not fetch, prompt for credentials, or modify repository configuration.

Start with at most four concurrent Git processes and a configurable internal timeout of ten seconds per repository. Terminate timed-out processes and report status unavailable. Account for detached branches, repositories with no commits, worktrees, unusual filenames, and Git trust errors. Trust errors are reported without changing `safe.directory` settings.

Refresh Git status after discovery, on explicit refresh, and when the application regains focus if cached results are older than thirty seconds. Prioritize the selected project and visible rows. Full recursive file watching and continuous polling are deferred.

## Persistence

Store application data under `%LOCALAPPDATA%\VSCodeCompanion` and keep project folders free of app-specific metadata.

| Record | Fields |
|---|---|
| Application settings | Schema version, source roots, exclusions, scan depth, launch preferences, theme |
| Project metadata | Stable ID, normalized path, display name override, favorite, last opened UTC, manual registration |
| Discovery cache | Detected components, last scan UTC, last known availability |

Git results stay in memory and are refreshed after startup. The discovery cache is disposable and separate from user metadata. Do not persist remote URLs or command output unnecessarily.

Write JSON to a temporary file in the destination directory, then replace the previous file atomically where supported. Retain a backup of the last valid metadata. If parsing fails, preserve the corrupt file and offer recovery from backup instead of silently overwriting user choices. Version persisted schemas and migrate explicitly; do not overwrite an unsupported newer schema.

Allow one application instance in the first release to prevent competing writes. A second launch should activate the existing window where practical.

## Process launching and local data

Launch executables with structured argument lists and an explicit working directory. Never interpolate project names or paths into shell command strings. Resolve VS Code's executable directly when possible; if a platform wrapper requires a shell, isolate and test its quoting behavior.

Scanning performs local inspection only. Repository contents cannot cause automatic execution. Discovery and Git status make no network requests. The dependency-health milestone explicitly permits manual requests to NuGet.org; no telemetry is included. Logs stay local, rotate, and include enough context for failures without dumping manifests or environment variables.

## Performance and accessibility targets

These are acceptance targets to measure during implementation, not existing benchmarks.

- Display a cached library of 500 entries within one second after window creation on the development machine.
- Keep search and filtering responsive, targeting results within 100 milliseconds for 500 entries.
- Virtualize project rows and avoid a separate rendered card for every project.
- Support cancellation during discovery; a slow or inaccessible root must not freeze navigation.
- Provide keyboard access to search, selection, opening, favorites, and settings, with accessible control names and visible focus.

Discovery duration depends on directory size and storage performance, so progress and partial results matter more than a fixed total scan deadline.

## Delivery and validation

Target `net10.0` and pin the selected stable Avalonia and toolkit versions when scaffolding. Windows x64 is the first supported distribution. Keep OS-specific launching behind interfaces so later platform support does not require rewriting discovery or UI logic.

Begin with a self-contained Windows publish distributed as a folder or ZIP. Installer integration, automatic updates, signing, and additional architectures follow after the first usable release. Validate the published app on a machine or environment without the development SDK.

Tests should cover the behavior most likely to lose information or misrepresent a project: nested repository boundaries, overlapping roots, path casing, `.git` files, exclusions, cancelled scans, missing folders, corrupted settings, and unknown schema versions. Use temporary Git repositories to verify clean and modified states, untracked files, detached HEAD, and no commits. Test launch argument construction with spaces and shell metacharacters without starting user projects.

Manually verify the actual Avalonia window for keyboard navigation, resizing, scaling, long paths, loading states, and error recovery. Test against `K:\Source` using read-only discovery and Git inspection.

## Implementation milestones

| Milestone | Deliverable | Completion criteria |
|---|---|---|
| 1 App foundation | Solution, theme, main layout, service wiring | Window runs with representative sample data and keyboard navigation |
| 2 Project library | Discovery, persistence, search, favorites, exclusions | Real projects under `K:\Source` appear without automatic duplicates and metadata survives restart |
| 3 Project actions | Editor, terminal, Explorer, folder relocation | Paths with spaces work; missing tools and folders produce actionable errors |
| 4 Git status | Background checks, cache, cancellation, status display | Clean, modified, detached, empty, and unavailable states are distinguishable |
| 5 Release preparation | Recovery paths, accessibility review, publish output | Automated checks pass and the published app completes the primary workflow |

## Foundation review decisions

The first milestone uses the supplied three-panel visual reference, with an indigo selection and primary action, compact navigation, stacked project rows, and a details panel. Lucide is the sole provider of application icons; native operating-system window decorations remain platform-owned.

Git availability, branch state, tracked changes, and untracked files are independent properties. Discovery must distinguish missing paths from access failures. Excluding a project excludes its descendants during automatic traversal; manually registered projects remain explicit entries and can be removed separately. Persistence serializes all metadata updates through one owner. Relocation changes a project's path while preserving its stable ID and metadata. Git cancellation must terminate its process and await exit.

Milestone 1 used UI-owned sample fixtures, with discovery and launch actions visibly disabled. Search, favorites, and appearance operated in memory. Milestone 2 replaces those fixtures and introduces the real adapters described below.

## Project library implementation decisions

Milestone 2 replaces preview fixtures with real discovery. Metadata and the disposable discovery cache use separate JSON files in LocalAppData. User edits save immediately; settings changes save through an explicit Save settings and refresh action. A cancelled scan saves completed discoveries without deleting previous entries. A missing or inaccessible folder retains its metadata and last known components.

Real source folders require bounds beyond depth alone. Automatic traversal skips `artifacts`, `publishes`, `dist`, `build`, `vendor`, and `vendor-ignored` in addition to the original generated-folder exclusions. Limits are 20,000 discovery directories, 1,000 component directories and 10,000 component entries per project, and 5,000 entries per directory. The UI reports incomplete inspection rather than presenting limits as complete coverage. Explicitly added folders can still be inspected as project roots.

Exclusion settings remove matching automatic entries from the library, while explicit registrations survive. Removing a source root retains existing library entries. A single-instance mutex prevents competing desktop writers; activation of an existing window remains deferred. While a write is active, closing keeps the window open; while scanning, closing also requests cancellation. The user can close again once the operation finishes.

Technology badges now list individual detected technologies. Git filtering and live Git state are supplied by milestone 4.

## Project action implementation decisions

Milestone 3 enables editor, terminal, Explorer, copy-path, and folder-location actions. Launch preferences are optional fields in schema version 1, so existing libraries retain VS Code and automatic terminal defaults. Settings changes take effect after saving.

Editor preferences accept an absolute executable path. Default VS Code discovery checks known installation folders and PATH, including the executable next to a code.cmd shim, but never executes the shim. VS Code opens a new window. Other configured editors receive the project directory as a single argument.

Process launching uses structured arguments and an explicit working directory. Windows Terminal receives a new-tab request with PowerShell and no profile. Automatic mode falls back to PowerShell when Windows Terminal is absent. Paths containing semicolons use PowerShell directly to avoid Windows Terminal's own command delimiter parsing. No project path is inserted into shell command text. See [Microsoft's Windows Terminal command-line documentation](https://learn.microsoft.com/en-us/windows/terminal/command-line-arguments).

Last-opened timestamps update after successful process creation for any of the three launch actions. If saving that timestamp fails, the UI distinguishes the successful launch from the metadata error.

Locate folder changes metadata rather than moving files. It validates the destination, rejects another entry's path, preserves identity and metadata, and marks the entry as explicitly registered so it remains available outside source roots and under automatic exclusions. Cached components are refreshed from the destination. A disposable-cache write failure does not undo the saved relocation.

## Git status implementation decisions

Milestone 4 adds a session-only status cache with a 30-second freshness interval and a global limit of four concurrent reads. Discovery completion and focus activation trigger checks. Explicit Git refresh bypasses the cache, cancels an older batch, and waits for its process cleanup before beginning the replacement. Batch ordering prioritizes the selected project, realized rows, and filtered projects. New and relocated project entries also request fresh status when no batch is already active.

The reader uses `status --porcelain=v2 --branch -z` with normal untracked-file reporting, submodule inspection, and no ahead/behind counting. NUL-delimited rename source paths are consumed as filenames rather than records. Conflicts are an independent state alongside branch, tracked-change, and untracked-file properties. Unrecognized or incomplete output is unavailable rather than clean.

The ten-second per-process timeout excludes queue time. Stdout is bounded to 4,194,304 characters and stderr to 65,536 characters. Cancellation, timeouts, and output-limit failures terminate the process tree, await parent exit, and drain the redirected streams. Generation checks prevent cancelled batches from updating the current view.

Git runs with optional locks, interactive credential prompts, filesystem-monitor hooks, and the untracked cache disabled. Inherited repository overrides are removed so they cannot redirect inspection to another checkout. The application reports ownership/trust errors without modifying Git configuration. It never fetches or changes repository content.

The UI shows branch, independent status labels, check time, and error details, with semantic colors that supplement text. Git-state filtering is available alongside technology filtering. Git results are not persisted. Large repositories that exceed the timeout remain explicitly unavailable and can be retried.

## Release preparation decisions

The compact library header holds search, Add Project, Refresh, cancellation, filters
and sorting. Notices no longer reserve space above the library. A Logs button with
a notice indicator opens one reusable, modeless owned window containing current
activity, recovery actions and refreshable local diagnostics. Native window chrome
continues to provide dragging and system controls.

Both library dividers are draggable, with minimum widths to keep navigation,
project browsing and details usable. Panel proportions are session-only. The
details scroller reserves its scrollbar width and an additional content gutter
so editable fields do not extend beneath the scrollbar.

The details-pane audit consolidates Git state into nonzero change counts and puts
branch/freshness on one row. Git actions use equal columns and identical margins;
Cancel replaces Refresh while checking. Empty errors are hidden. Components and
library editing use compact label/button rows opening separate resizable modeless
windows. Management operations target a captured stable project ID rather than the
current main-window selection. One window of each type is reused per project.
Folder issues remain prominent.
Launch settings is an accessible gear button beside the primary editor action.

The first Windows artifact is an unsigned 0.1.0 preview: a self-contained x64 folder
and ZIP, without trimming or single-file bundling. The publishing script includes
dependency metadata, available license/notice files and a SHA-256 sidecar.

Shutdown requests cancellation once, waits for active mutations, launches and Git
cleanup, then closes automatically. Existing durable projects can launch during
discovery; provisional entries wait until reconciliation saves their identity.

Local lifecycle and UI-notice diagnostics use two files capped at 256 KiB each under
the application data directory. Logging is best-effort and cannot prevent user work.
Corrupt JSON root/schema shapes enter recovery instead of escaping as runtime errors.

The release notes distinguish verified native workflows from outstanding clean-machine,
DPI, screen-reader and performance acceptance checks. Milestone 5 has a usable preview
artifact; those broader validation checks remain open.

## Dependency health milestone

The first provider covers .NET/NuGet, behind `IDependencyHealthReader` in Core.
Infrastructure reads resolved snapshots without evaluating MSBuild or running restore.
NuGet.Versioning implements version precedence and advisory-range matching. Public
NuGet.org service-index resources provide vulnerability pages and stable versions;
vulnerability matching is local and version lookups disclose direct package IDs.
This explicitly revises the original no-networking baseline for user-triggered checks.

The UI opens a modeless per-project report window with manual check/cancel actions,
last-check time, incomplete-coverage warnings, package/component records and advisory
links. Direct and transitive packages are checked for known vulnerabilities; update
lookups cover direct packages only. List summaries show separate vulnerability and
update counts after a check. Latest stable is not a compatibility or remediation claim.

Use red shield badges for vulnerabilities, blue arrow badges for updates, amber
triangle badges for incomplete checks, and green check badges only for nonempty,
complete reports without findings. States can coexist; text and counts accompany
every icon. Both themes have dedicated foreground/background colors. Individual
advisories retain explicit severity labels.

Snapshot absence, staleness evidence, unsupported schemas and feed failures must not
be presented as a complete clean result. Results and 30-minute feed caches are
session-only. Node, Rust, Python, private feeds, automatic scheduling, applying
updates, and dependency-graph evaluation remain outside this increment.

## Git overview increment and future management scope

The first expansion is read-only: background status adds staged/modified/untracked/
conflicted entry counts. A per-project modeless overview performs a deliberate,
longer local inspection with individual untracked paths, upstream comparison,
latest commit and the last 30 commits. It retains earlier results on failure and
labels history failures as partial. No fetch is performed; ahead/behind reflects
locally known upstream history. Lazy fetching is disabled for partial clones.

Manual overview commands have a 30-second timeout, output caps and process-tree
cancellation. Manual requests are serialized separately from the four background
status workers. A display cap of 5,000 changed paths does not silently alter counts.
Submodule paths are summarized rather than recursively expanded.

The intended future direction is a Git management interface. Deferred increments
include branch browsing; a tree view (branch/commit graph versus file tree to be
scoped); creating and switching branches; a branch-specific scratchpad/todo; and
merge assistance. Fetch, stage/commit, pull/push and merge actions need their own
concrete workflow design. None are enabled by this read-only increment.

## Decisions to revisit

Use these defaults to begin implementation; they do not block the first milestone.

- Working name: VSCodeCompanion. Revisit if multiple editors become a central feature.
- Layout: project list with a details panel. Add an optional card view only if it improves browsing.
- Discovery: three directory levels, with explicit manual addition for deeper projects. Adjust against the actual library before release.
- Storage: JSON. Consider SQLite if richer history, relationships, or concurrent access make it necessary.
- Project creation: defer until the library is useful, then choose between `dotnet new`, repository templates, and user-defined templates.


### Manual combined checks (0.3.3)
The Components row offers a check action that inspects the selected project's components before checking supported dependencies. Check all projects checks the entire registered library regardless of filters, sequentially, with progress and cancellation. Only NuGet dependency checks are supported; other technologies are explicitly marked unsupported, and mixed projects report partial coverage. No network checks run automatically at startup.
Discovery cache now includes dependency reports and their original timestamps. Reports survive restarts and ordinary discovery refreshes. Results are point-in-time snapshots and display “May be stale” alongside the check date, including after a successful check; no filesystem watcher or feed subscription guarantees ongoing freshness. Failed or cancelled checks retain earlier reports. Components retain the last successful inspection date when a folder becomes inaccessible.


## Phase 2 onward: Git workspace plan

Approved direction: a separate resizable Git workspace extends the existing compact status pane. It has draggable branch/history/notes columns. Selected branch, checked-out branch, and selected commit are separate state. Browsing never checks out a branch. Refresh reads local Git only; external changes appear on explicit refresh. Working changes always describe the current checkout.

### Delivery sequence
1. Workspace foundation: searchable local/remote branches, a topologically ordered commit graph aligned with history rows, bounded incremental history loading, commit metadata, and local branch scratchpad/tasks. Keep the existing working-changes overview available.
2. Inspection: historical file tree, bounded text previews, commit/working-tree diffs and comparisons.
3. Management: create, switch, rename and delete branches. Re-read state before actions, detect branches checked out in other worktrees, report unmerged commits, and never implicitly stash or discard changes.
4. Advanced: merge assistance and SVG graph export.

### Graph architecture and interactions
Infrastructure supplies commits, ordered parent IDs and refs through bounded, cancellable Git processes. Core calculates graph rows, lanes and edge geometry independently of Avalonia. App draws native graph geometry next to selectable, keyboard-accessible commit rows. SVG is a future output from the same layout, not the source model. Lucide remains the only icon provider; graph primitives are geometry. Lane colors trace relationships, not permanent branch identities. Unloaded parents have continuation lines, not false root nodes. Initial loading uses fixed commit tips for a stable history snapshot; refresh explicitly captures new tips. History is bounded and loads in increments; the UI must state its limit.

### Branch notes
Store outside repositories under local Companion data, keyed by stable project ID and full local branch ref. Scratchpad and checklist autosave, showing save/failure state. Serialize writes and flush before changing branch or closing; failed saves keep the window open and retain edits. Notes survive branch deletion. Never attach notes to commit selection. Remote refs are inspectable but do not have editable notes in the initial increment. Renaming through future management carries notes over. External delete/recreate of the same ref cannot be reliably distinguished: document name association, retain data, and add archive/reattach UI in a later increment. Project/global/commit notes are deferred. Separate registered worktrees initially retain separate project-scoped notes; future repository identity may offer shared notes explicitly.

### Acceptance and limits
Test merge topology, continuation edges, branch inspection without checkout, unborn/detached states, stable history paging, note round trips and write failures. Existing overview remains available during rollout. Do not introduce fetch, branch writes, file checkout or SVG dependencies in the foundation. File trees, diffs, branch actions, archive/reattach UI and export remain planned, not implemented.
