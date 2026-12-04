# VSCodeCompanion Design Draft

Status: Draft for review  
Date: December 3, 2026  
Proposed stack: C#, .NET 10, Avalonia UI, CommunityToolkit.Mvvm

Documentation: [planning conventions](docs/README.md),
[architecture decisions](docs/ADR/README.md) and [architecture reviews](docs/AR/README.md).
This document remains the source of truth for scope; linked records capture decision
rationale and review evidence as the project grows.

## Purpose

VSCodeCompanion is a desktop library for finding and opening local code projects. Inspired by VRChat Creator Companion's project management workflow, it brings projects, their development tools, and useful status into one place.

The first release focuses on projects under `K:\Source` on Windows. It supports mixed repositories containing .NET, Rust, Node, Python, or other code without requiring a common build system. VS Code is the default editor, with a configurable executable for other editors.

The main experience is simple: launch the app, find a project, see its location and Git status, and open it in the right tool.

### Long-term product boundary

Companion coordinates existing development and engineering tools. Its responsibilities
are discovery, development context, visualization, deliberate orchestration and a personal
workspace. Adoption should be individual; benefits should extend to the team through
existing repositories and providers, without mandatory migration.

Companion shall not require a dedicated shared server, shared database, Companion account
or Companion synchronization protocol. Team-visible information belongs in existing
source control, work-item or engineering systems. Companion preserves those systems'
authority and permissions while providing unified access and navigation. Optional provider
connections use the organization's existing identities and the OS credential-storage policy.

Explicit non-goals are team messaging, meetings, presence, a collaboration server,
centralized engineering database, independent enterprise tracker, proprietary document
format, full IDE and full MBSE modeling/execution engine. Optional links or deliberate
sharing through Slack/Teams may be explored separately; no communication integration is
approved here. Existing CI/CD systems own execution; displaying results or triggering an
authorized workflow is future integration scope, not a Companion build server.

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

Creating projects from templates, cloning repositories, running build tasks, installing SDKs, managing package versions, and Git write operations are outside the first release. These can follow once discovery and launching are reliable. An extension marketplace remains deferred. Companion accounts and a dedicated cloud synchronization service are outside the long-term product boundary; optional existing-provider connections are distinct from these.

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

## Global button and localization policy

Use icon-first buttons throughout the application when an established Lucide icon clearly communicates the action. This applies to toolbars, row actions, panel controls and secondary actions, including new windows. Lucide remains the sole application icon provider. Favor compact controls without sacrificing a usable click target, visible keyboard focus or spacing between adjacent actions.

Every icon-only button must have an action-specific tooltip and accessible name. Use the same icon for the same action across the application. Do not substitute a loosely related icon merely to remove text. Retain text (or icon plus text) when the meaning is ambiguous, a workflow needs explanation, or a consequential action/confirmation needs an explicit label. Status and navigation labels remain readable text where useful; color alone must never convey meaning.

Icon-first controls reduce layout pressure from translated labels; they do not replace localization. Visible labels, tooltips, accessible names, status messages and confirmations must migrate to shared localization resources. Tooltips and accessible names for the same action should share wording where appropriate. Layouts must tolerate text expansion, localized dates/numbers, and right-to-left presentation; do not bake text into icon assets. The initial 0.7.1 slice below implements infrastructure and partial translation coverage.

### Near-term internationalization foundation

Prioritize the infrastructure before adding more large UI surfaces. Proposed storage is
standard XML-backed .NET `.resx`, using `ResourceManager` and bundled resources rather
than a custom XML language-pack parser. Start with complete neutral English resources
(`Strings.resx`, LTR), followed by Arabic (`Strings.ar.resx`, RTL). These are the initial
language targets; additional languages remain future scope. Use regional overrides only where needed and fall back from
specific culture to parent culture to English. Compile resources into the application and
satellite assemblies; editable runtime language packs remain separate future scope.

Keep window panes, navigation, splitters and major action groups in their established
positions for both languages. Apply RTL locally to Arabic text and appropriate controls,
not as an automatic mirror of the entire window. Preserve LTR presentation for paths,
commit hashes, code/diffs and Git graph geometry; isolate technical values within Arabic
sentences so punctuation and selection remain understandable. User-authored notes need
appropriate text direction without rewriting their content. Evaluate directional icons
by meaning, not by blindly mirroring all Lucide glyphs. Keep keyboard navigation and
screen-reader order coherent with the visible layout. Any necessary pane-layout exception
should be demonstrated and explicitly revisited rather than silently moving panes.

Prefer Lucide icon-only action buttons with localized tooltips and accessible names to
reduce label-driven layout changes. This preference does not remove the need to translate
tooltips or essential explanatory text; retain clear labels for ambiguous or consequential
actions. See [ADR-0001](docs/ADR/ADR-0001-initial-languages-and-stable-pane-layout.md).

Use stable semantic keys (for example `Git.Refresh.Tooltip`) and translator comments
explaining context and placeholders. Share strings only when their meaning is identical.
Provide an App-layer localization service accessible to view models and Avalonia bindings;
verify the binding approach in a small working slice before extracting every window.
Core models retain stable identifiers and structured states. Translate presentation of
those states at the UI boundary; never use translated text for persistence, comparisons,
Git parsing or command arguments. Map recoverable failures to localized messages while
keeping raw external diagnostics available as clearly labeled technical details.

Language selection should offer System default plus shipped languages, with a persisted
explicit override. Apply language changes live and persist them with Save settings.
Initialize localization before constructing views and keep regional date/number formatting based on the user's regional settings
unless separately configured. Stored dates, schemas and machine-readable output remain
invariant. Publication/import document syntax, user notes, paths and branch names must
not change when UI language changes.

Localize whole messages with parameters, not concatenated fragments. `.resx` supplies
storage and lookup, not language-aware plural rules: choose and validate a plural-aware
formatter before shipping count-dependent translations; do not assume all languages use
English singular/plural rules. Include dialogs, empty states, validation, tooltips,
accessible names, status descriptions and Companion-owned embedded-viewer controls.
Monaco's built-in language support needs a separate packaging investigation; do not claim
complete viewer translation from translating the surrounding Avalonia UI alone.

Delivery sequence:

1. Introduce English resources, lookup service, language preference and one representative
   library/Settings slice. Require new UI strings to use resources from that point onward.
2. Extract remaining windows, view models and viewer-owned strings incrementally, keeping
   English behavior intact and tracking coverage explicitly.
3. Add Arabic with translation review, font/shaping and mixed-direction interaction checks,
   keeping pane positions stable. Validate language-aware Arabic count messages. Use a
   development pseudo-locale alongside both languages to expose expansion and missing keys.

Validate missing-key fallback, placeholder compatibility, plural selection, regional
formatting, accessibility and published satellite-resource inclusion. Exercise long text,
high DPI, keyboard shortcuts and RTL without mirroring code or Git topology indiscriminately.
Do not present a partially extracted UI or machine-generated translations as fully supported
localization. This is the target plan; the first delivered slice is described below.

### Localization increment (0.7.1)

Implemented XML-backed English and Arabic resources for the main window's static labels,
tooltips and accessible names; localized library title/count summary, initial load messages
and editor action labels; and display-only translations of filter/theme/terminal options.
Stable internal option values are unchanged. Library JSON now stores `UiLanguage` with
`system` as the backward-compatible default; explicit options are `en` and `ar`. Settings
saves the preference through the existing serialized store; it takes effect after restart.
Startup loads the library once before constructing localized views. UI culture changes do
not change regional formatting culture. ResourceManager provides parent/English fallback.

The main shell stays LTR with RTL on localized text, retaining pane/splitter positions.
Add Project and Logs toolbar actions use Lucide icons with localized tooltips/accessibility.
The project count uses a complete Arabic label/count pattern, avoiding English plural rules.
Settings explicitly labels Arabic as a partial preview. Remaining windows, detailed status
and error messages, full mixed-direction input review, plural-aware general formatting,
Monaco built-in UI, pseudo-localization and human translation review remain outstanding.

Tests cover language selection fallback, Arabic satellite resources and placeholder parity,
JSON preference reload, legacy defaults, failed saves, stable headless pane geometry and
unchanged filter/theme values. These do not substitute for native RTL/font usability review.

References: [.NET resources](https://learn.microsoft.com/en-us/dotnet/core/extensions/resources)
and [ResourceManager](https://learn.microsoft.com/en-us/dotnet/fundamentals/runtime-libraries/system-resources-resourcemanager).

### Project-window localization increment (0.7.2)

Components, Manage Project and Logs now use localized titles and controls. Project
availability, component counts, freshness, favorite actions and compact Git summaries
are localized at the App presentation boundary; actual paths, branch names, state enums
and diagnostic bodies remain unchanged. Library action statuses and file/folder picker
descriptions also use resources. Arabic count messages use label/count formulations.
Logs uses a Lucide refresh button with localized tooltip and accessible name. Settings
disables horizontal scrolling and reserves a visible scrollbar gutter plus content spacing.

Additional tests exercise Arabic project windows, localized Git summaries with unchanged
filter behavior and branch/path values, and format-specifier parity across resource files.
Arabic remains a partial preview; Git workspace, dependency-report surfaces, remaining
technical errors/statuses and native usability/translation review are outstanding.

Apply this policy to new and modified UI immediately. Audit remaining text-heavy buttons incrementally, preserving clear action semantics rather than performing a blanket icon replacement.

### Git workspace and dependency localization increment (0.7.3)

The Git workspace now localizes its static controls, branch/history summaries, note-save
messages and clipboard confirmation. Shell layout, graph geometry and technical values
remain unchanged; Arabic note/task input uses local RTL flow. Refresh uses a Lucide icon
with localized tooltip and accessible name. Arabic count labels avoid English plural rules.

Dependency UI explanations, check feedback, timestamps, known severity/relation labels
and shared badges now use App-layer resources/converters. Core reports retain their
original values and existing compatibility properties; diagnostic warnings are preserved
as received. Unknown provider severity labels are displayed unchanged. Tests cover Arabic
note round trips, stable branch identity and unchanged serialized dependency data.
Comparison/publication dialogs, embedded-viewer controls, some technical messages and
native RTL/translation review remain outstanding; Arabic is still a partial preview.

### Comparison and notes dialog localization increment (0.7.4)

Localization increment 0.7.4 adds comparison, publication and import dialog resources,
including explanations, preview states and explicit action labels. Comparison modes use
display converters while retaining stable internal identifiers. Companion-owned viewer
toolbar/fallback/status text is localized; Monaco's internal UI remains separate work.
Technical text and Markdown publication syntax remain unchanged. Dialog action rows wrap
and preview refresh uses a Lucide icon with localized tooltip/accessibility. Arabic
publication tests confirm review does not write, and language does not change emitted
Markdown. Git overview/file browsing, some technical messages and native translation/RTL
review remain outstanding.

### Git overview and file-browser localization increment (0.7.5)

Localization increment 0.7.5 covers Git overview/file-browser controls, upstream/change
summaries and file-type annotations in the App layer. Preview error handling now tracks
loading explicitly instead of testing an English prefix. The literal Views XAML scan
leaves only branding and a symbol, but generated/provider/embedded text is not covered
by that scan. [AR-0001](docs/AR/AR-0001-localization-coverage.md) records the remaining
message extraction, native RTL/translation review, pluralization and Monaco work.

### Localization increment (0.7.6)

Batch checks, Git refresh and launch-save feedback now use formatted resources; the App
validates discovery depth with localized whole-number/range errors before saving. Local
notes-import validation is also localized. Stored report warnings and downstream errors
remain original diagnostics, pending structured error presentation rather than text matching.
Arabic regression tests cover progress, failed-validation persistence and unchanged report
diagnostics. Native/linguistic review, Monaco's built-in UI and pseudo-localization remain open.

### Localization safeguards increment (0.7.8)

Localization increment 0.7.8 adds shared-resource source/Before/After accessibility labels
to the embedded viewer, preserving LTR code/diff geometry. Resource tests check unique
and matching keys, placeholders and literal C#/XAML lookups; dynamic lookup paths still
need behavioral coverage. Viewer-label normalization is covered by JavaScript tests.
Monaco internal localization and native assistive-technology review remain outstanding.

### Live language switching (0.7.9)

Language selection previews English/Arabic immediately. Save settings retains the choice;
closing without saving leaves the previous persisted preference. Resource bindings,
localized model labels, display converters, window titles, tooltips, accessibility names
and text direction refresh in place. Pane ordering, user input, notes and technical values
remain unchanged. Existing recorded status/diagnostic messages retain their original
language; subsequent operations use the current language. The embedded viewer updates
Companion labels without replacing models or resetting scroll position. Monaco's own
internal strings remain outside this increment.

### Git workspace refinement (0.7.10)

Branch browsing uses flat expandable local and named-remote groups. Remote symbolic refs
are resolved by Git; a remote HEAD alias marks its target instead of appearing as another
branch. Full refs remain available in tooltips. Inspection never checks out a branch.

History uses a shared 20-DIP lane pitch with 24 DIP total gutter allowance. Rows have a
56-DIP minimum and grow for wrapped ref badges. Rendering scales segment endpoints to
actual row height. Branch/HEAD/tag labels come from the repository snapshot, with separate
Lucide icons for local branches, remote refs, tags and HEAD. Annotated commit tags are
peeled; non-commit tags are excluded. This is read-only tag decoration, not tag management.
The end/continuation message and load-more action are the final item of the virtualized
history list, never a fixed label beneath a clipped list.

The inspector exposes parent count and navigation through loaded history, loading further
pages within the existing 2,000-commit bound as needed. Diffs retain the first-parent default.
Task progress and a completed-task disclosure preserve original task identities and save
order. A splitter resizes task and scratchpad space. The scratchpad opens in an owned modal
window using the same view model; branch navigation is unavailable while expanded and a
failed save prevents closing. Local save and repository publication remain separate states.

Deferred: optional compact row density, persisted window/pane proportions, user-selected
merge comparison parent, and broader tag inspection/management. No fetch or Git mutation
is introduced by this UI increment.

### Markdown scratchpad display (0.7.11)

Markdig 1.6.0 parses scratchpad Markdown in the App layer. A shared native Avalonia
editor/preview control is used in the branch pane and expanded scratchpad. Edit is the
default; preview is read-only and never serializes its document tree back into source.
Notes persistence and repository publication continue to store the user's exact Markdown.
Supported display includes headings, emphasis, strikethrough, lists, task checkboxes,
quotes, fenced/indented code, links as text and pipe tables. Images show their alt text
and URL. HTML is not interpreted; the renderer constructs native controls only. There
is no navigation, external resource loading or JavaScript. Preview task checkboxes do
not modify the separate branch task list. Rich extensions such as Mermaid, math, custom
HTML, interactive links and image loading are outside this increment.

Preview renders on demand, debounces source changes while visible, and refuses documents
over 100,000 characters with a localized explanation while preserving the complete source.
Language changes re-render the preview; code stays LTR. Normal theme foreground colors
are inherited. Markdig's BSD-2-Clause notice is included in published output.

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


### Inspection increment (0.4.1)
Selected commits now open a separate read-only file/patch browser. Folder navigation loads one tree level at a time from immutable object IDs, with an Up action, rather than materializing an entire repository tree. Blob previews are bounded to 128 KiB and decoded as UTF-8; NUL-containing binary data is not displayed. Symlinks display their stored target text; submodules are labeled and never fetched. Folder lists cap at 10,000 entries and process output retains its existing bound. Commit patches compare against the first parent; root commits compare against an empty tree. External diff and text conversion are disabled. Comparisons between arbitrary refs, working-tree diffs and an expandable tree widget remain deferred.


### Comparison increment (0.4.2)
The workspace offers Compare / Working changes in a separate read-only window. Commit/branch mode takes From and To revisions, resolves each to an immutable commit ID, and compares the two snapshots directly (not their merge-base). Staged mode compares HEAD with the index; unstaged mode compares the index with tracked working-tree contents. Untracked files and submodule changes are excluded and labeled. Current checkout is obtained independently of the inspected branch and checked again after a working-tree diff; external changes can still occur, so results are dated snapshots, not an atomic repository transaction. Refresh re-resolves revisions. Cancellation terminates the bounded Git process. No staging, checkout, commit, fetch or external diff/textconv execution is introduced. Patches are plain selectable text; syntax coloring and file-by-file navigation remain future polish.


### Favorite ordering (0.4.4)
Favorites use an independently persisted project-ID order in library.json. Existing libraries default to alphabetical favorites until reordered; newly favorited projects append to the end. Drag within the Favorites list and drop above/below a row to move it, with a visible insertion line. Accessible up/down Lucide buttons move the selected project relative to visible neighbors. Filtering does not erase or reorder hidden entries independently. All Projects retains Name / Last opened sorting; Favorites displays Custom order instead of that selector. Writes use the existing serialized metadata mutation path, and a failed save preserves the previous order. Drag operates within visible rows; edge auto-scroll is not implemented, so use the arrow buttons for longer moves.


### Workspace visual hierarchy (0.4.5)
Branch and notes panels use distinct theme surfaces and narrow splitters; history receives remaining width. Compact graph rows are 56 DIP with a 20-DIP lane pitch, sized from loaded lane count. The commit inspector is a resizable bottom dock (180 DIP default), independently collapsible; notes can also be hidden without losing edits. Primary workflow actions use Lucide plus short text; familiar secondary actions remain icon-only with tooltips. This refines the global icon-first policy where unlabeled controls obscure intent. Tasks expose counts and an empty state above the scratchpad. Friendly local timestamps retain original timestamps in tooltips. Loaded-history boundaries are derived from missing parents, and Load more is hidden when unavailable. Full graph canvas, SVG export, persisted panel dimensions, grouped remote-branch tree, and a task/scratchpad divider remain deferred.


### Workspace layout completion (0.4.7)
The workspace now uses a compact project/checkout header, grouped local branches and collapsible remote refs with counts, and a checked-out marker distinct from selection. Selecting a branch starts read-only inspection; there is no extra Inspect button. History and current-checkout Changes are integrated tabs. Changes exposes staged/unstaged modes and refresh/cancel using the existing diff reader. History boundaries appear directly below short histories. The inspector provides Browse files, direct View diff, and Compare. Task entry precedes task rows; section separators and softer unfocused borders clarify the notes pane. Native Windows visual inspection covered the history layout and live unstaged Changes tab. Branch mutations, full graph canvas, persisted layout, task/scratchpad splitter and scratchpad popout remain separate future work.


## Planned: publish notes to the repository

Status: explicit publication implemented in 0.5.0 and working-tree import in 0.7.0; advanced publication-state tracking remains planned. Private local autosave remains the default for branch scratchpads and checklists. Repository publication is an explicit optional action, enabling version history, sharing and use across machines without turning every local note edit into a working-tree change.

### Initial workflow
- Offer **Publish notes to repository** for project/branch notes that exist in Companion. Project notes themselves remain a separate future feature; this does not introduce them implicitly.
- Preview the exact Markdown content and destination before writing. Include scratchpad text and standard Markdown task checkboxes. Make clear that committed notes may be shared with repository collaborators.
- Use a dedicated `.companion/` directory, with a proposed `project.md` and `branches/<safe-branch-key>.md` layout. Finalize a collision-safe mapping for branch refs, including slash-containing names, case differences and renames; do not use raw branch names as filesystem paths.
- Write only after explicit publication. Show differences against an existing destination and preserve existing content on failure. Do not silently replace unrelated files or resolve conflicts.
- Publishing writes a working-tree file only. It never automatically stages, commits or pushes. The user reviews and commits through their normal Git workflow.
- Support reading/importing published Markdown on another machine. Preview reconciliation with existing local notes; do not silently overwrite either copy. Define a versioned metadata convention for branch association while keeping the document readable in ordinary Markdown tools.

### Checkout and merge behavior
Tracked files belong to the current checkout. Notes read from another inspected branch/commit are read-only; publication must verify that the intended branch is currently checked out and recheck before writing. Handle detached HEAD explicitly rather than inventing a branch association. Never switch checkout implicitly to publish notes.

Published files can make the working tree dirty and can conflict during merges. Surface conflicts and preserve both versions for deliberate resolution. Notes already merged into another branch can remain after the original branch is deleted. Private local notes remain independently stored; publishing does not delete them or enable continuous synchronization.

### Follow-up scope
Continuous repository-backed editing, automatic synchronization, dedicated Git commits, merge assistance for notes, and propagation across branch renames are deferred until the explicit publish/import workflow is established. The initial implementation must test safe destination mapping, checkout changes, existing-file protection, Markdown task round trips and failed writes.


### Publication design refinements

Use a readable branch slug plus a deterministic hash of the full ref, with collision checking and Windows case-insensitive path handling. A versioned Markdown metadata header should preserve the original full ref and stable task IDs for reconciliation.

Track publication state separately from local autosave and Git commit state: private, matching working-tree copy, local changes, repository changes, diverged, merge conflict, and read-only inspection. A matching published file does not mean it has been committed or pushed. Divergence detection needs a recorded publication/import baseline, not just a comparison of the two current copies.

Keep publication separate from local autosave through a dedicated publication service and independently testable Markdown codec. Validate multiline text, Unicode, formatting and task completion round trips. Before writing, verify the destination remains within `.companion/`, reject escapes through symlinks/junctions, and check that the file and checkout still match the preview's baseline. External modifications invalidate the preview and require review again. Historical note views may later reuse existing commit/file inspection; dashboards and branch completion reports remain optional future work.

## Planned: Excalidraw integration

Status: requested roadmap item; not implemented. Reserve a dedicated design/workstream for visual project and branch planning with Excalidraw inside Companion. This is an addition to the notes workflow, not a replacement for Markdown scratchpads and tasks.

### Intended experience
- Open a project's drawings from Companion in a separate resizable drawing workspace, keeping the project library and Git panes compact.
- Create, edit, name, reopen and organize drawings associated with a project; optional branch associations should use the same explicit identity rules as branch notes.
- Keep editable drawing data portable. The intended source artifact is an Excalidraw document (`.excalidraw`); exports are derived artifacts, not substitutes for the editable source.
- Start with private local drawings, autosaved outside the repository with visible save/error state and recovery behavior.
- Offer explicit export/publication into a proposed `.companion/drawings/` directory. Preview destination and overwrite behavior; publishing never automatically stages, commits or pushes.
- Link published drawings from Markdown notes using relative paths. Consider SVG/PNG previews for readers who do not open the drawing editor, subject to the capabilities verified during implementation.

### Integration investigation and decisions
Before implementation, investigate supported Excalidraw embedding and packaging options for the current Avalonia/Windows stack. The target is an in-app editing experience, but no WebView component, JavaScript bridge, package version or rendering dependency is selected yet. Build a small feasibility prototype before committing to the host architecture.

Evaluate offline operation with bundled assets, startup/memory cost, keyboard shortcuts and focus, DPI/theme behavior, accessibility, local file import/export, image/font handling, distribution size and update maintenance. Verify upstream licensing and required notices for Excalidraw and any web host/dependencies before adoption. Avoid loading a public hosted editor as an implicit substitute for local editing.

If a web host is used, keep it behind an App-layer adapter. Core models and storage contracts remain independent of the web UI. Define a narrow, validated document/message bridge; do not expose unrestricted filesystem or process access to editor content. Constrain navigation and network access to explicit supported behavior. Repository content must not execute arbitrary host commands. Lucide remains the icon provider for Companion-owned controls; assess upstream editor chrome and any customization requirements during the prototype rather than silently introducing another Companion icon library.

### Storage and Git behavior
Local drawing IDs should survive renaming and project relocation. Define schema/version handling, document size and asset limits, atomic saves, recovery copies, and lossless round-trip tests before release. Decide whether imported images are embedded or managed alongside documents so publication cannot omit required assets.

Apply the notes-publication rules to drawings: safe destination mapping, explicit review, checkout verification, external-change detection and protection of existing files. Drawings from historical commits or another inspected branch are read-only. Treat conflicting drawing files as conflicts requiring deliberate choice or an editor-assisted workflow; do not attempt a naive line-based merge or silently replace either version.

### Delivery sequence and deferred scope
1. Feasibility prototype: embedded editor, offline assets, local open/save round trip, packaging and license review.
2. Private project drawings: workspace UI, autosave, recovery, import/export and visible errors.
3. Repository publication: `.companion/drawings/`, Markdown links, optional preview exports, and read-only historical inspection.
4. Later possibilities: branch-specific drawing workflows and richer links between tasks, notes and diagram elements.

Real-time collaboration, hosted accounts, cloud sync, automatic diagram generation, drawing merge automation and a general-purpose diagram framework are deferred. Excalidraw integration does not replace the native Git graph or automatically expand the SVG-export workstream.


### Notes publication increment (0.5.0)
Branch notes now offer **Publish to repository**, opening a modal preview with exact Markdown, destination and the existing repository copy. The note snapshot is captured from the inspected local branch, independently of commit selection. Publication is allowed only when that branch is checked out. The file uses a readable slug plus 16 hexadecimal SHA-256 characters derived from the full ref; a versioned metadata comment records the complete ref and each checklist task has a stable ID. Scratchpad, task text, Unicode, multiline content and completion state round-trip through the codec.

Preview creates no files. Explicit publication writes `.companion/branches/<slug>--<hash>.md` using a same-directory temporary file and atomic replacement. Existing unrelated/malformed documents or a branch-identity collision are refused. The reader bounds existing notes to 2 MiB, rejects reparse points along the destination's existing ancestor chain, and checks Git conflicts. Before writing and again immediately before replacement, content hashes, checked-out ref and HEAD must match the preview. These are optimistic concurrency checks, not a transaction with external Git tools; an external process can still race the final filesystem operation. Files are never staged, committed or pushed. Local notes remain intact.

The first preview offers before/after source tabs, not a rendered Markdown view or line-by-line diff. Publication status is session-scoped and does not infer committed/pushed state. Import, durable three-way divergence baselines, published-note history and continuous synchronization remain deferred. Automated coverage includes actual repositories, no-staging behavior, file/checkout changes, unrelated files, junction escape rejection and preview/write UI state.


## Monaco inspection viewer (0.6.0)

Use a reusable App-layer `CodeViewer` for working-tree/staged patches, revision
comparisons, commit patches and saved-file previews. Core and Infrastructure continue
returning bounded strings without depending on JavaScript or browser types.

- Host pinned Monaco 0.58.0 with MIT-licensed Avalonia.Controls.WebView 12.1.2.
  Windows uses the installed WebView2 runtime. Bundle assets during build with pinned
  npm dependencies and esbuild; ship Monaco's MIT license and third-party notices.
- Keep the viewer read-only. Repository text is JSON-serialized into model data, never
  interpolated into HTML or executed. No repository actions are exposed through the host.
  Only a fixed readiness message is accepted from the page.
- Load a fixed local asset page, block other navigation and new windows, use a private
  WebView profile under local app data, and disable dev tools. A content security policy
  blocks network requests, remote scripts, forms and external resources. The editor's
  worker is bundled into a local blob; no localhost server or CDN is used. This policy
  governs viewer content, not maintenance traffic from the separately installed runtime.
- Patch rendering decorates actual hunk additions/deletions, with visible +/- prefixes,
  green/red backgrounds and gutter bars, file/hunk headings and overview-ruler markers.
  Lucide toolbar buttons navigate hunks and toggle the native plain-text fallback.
  Source previews select syntax by file extension, including Avalonia and MSBuild XML.
  The minimal editor excludes context-menu/action chrome; Companion toolbar icons remain Lucide.
- Clearly label patch context. Unified patches do not contain complete files and must
  not be passed to a full-file diff editor as fabricated original/modified documents.
  Full-file side-by-side comparison is a subsequent increment requiring bounded,
  per-file original/modified content from the corresponding Git objects/index/worktree.
- Retain the native read-only text viewer for missing assets/runtime/startup failures.
  Offer manual fallback at any time. Dispose editor models when replaced and tear down
  the WebView when its control leaves the visual tree.
- Build prerequisites now include Node.js 22+ and npm; released binaries include web
  assets and need neither. Dependency installation occurs at build time only. Run
  `npm test --prefix web/monaco` alongside the .NET suite.

References: https://github.com/microsoft/monaco-editor and
https://github.com/AvaloniaUI/Avalonia.Controls.WebView (MIT license);
https://docs.avaloniaui.net/controls/web/nativewebview and
https://docs.avaloniaui.net/controls/web/webview-environment.


### Full-file diff follow-up (0.6.1)

The previous full-file deferral is now implemented for comparison windows and the
workspace Changes tab. The changed-file picker defaults to the first changed file;
Full patch switches back to the complete unified patch. History's View diff opens
this comparison, using the first parent or an explicitly labeled empty tree for a
root commit. Saved-file browsing retains its existing file/patch viewer.

Use `git diff --raw -z --no-abbrev --no-renames --no-relative` to enumerate paths,
file modes and blob identities without parsing quoted patch headers. Resolve commit
refs before comparison. Read file content lazily on selection through
`IGitDiffContentReader`; empty original/modified strings represent actual additions,
deletions and empty files, never explanatory placeholder text.

Each side is limited to 128 KiB. Binary/non-UTF-8 text (including replacement-character
content), symlinks, reparse-point paths, submodules and unmerged files are not rendered
as full-file diffs. Reject rooted, escaping and alternate-data-stream paths. Working
files are opened read-only without allowing concurrent writers on Windows; compare
modification timestamps around the read. No smudge filters, external diff drivers,
text converters or repository code execute. Untracked files remain excluded.

Commit and index sides use the blob IDs captured during enumeration. The working
side is read on selection and may be newer than the file list or patch; label that
explicitly and provide Refresh. Git enumeration, patch capture and external edits
are not one atomic transaction. Cancel superseded file requests and discard late
results on selection/mode changes or window close.

The same offline Monaco host now supports complete diff models. Show synchronized
side-by-side panes at 700 pixels or wider, otherwise inline changes with +/- markers.
Use syntax highlighting, visible whitespace differences, original/modified accessible
labels, character/line highlights and existing Lucide change-navigation buttons.
Disable all revert/edit controls. Keep Full patch and native plain-text fallbacks.

## Planned: work items and external planning integrations

Status: design notes recorded for later; not implemented. The supplied ADO/Jira
notes and three mockups describe the intended direction, not shipped functionality
or a commitment to implement every proposed milestone next. Existing Git, notes,
publication and drawing workstreams retain their scope and ordering.

### Purpose and initial scope

Connect organizational work items to local projects, Git branches, implementation
checklists and private scratchpads. Companion serves as a development workspace
manager alongside VS Code and the planning providers; it does not replace their
workflow administration or become a full project-management suite.

Target Azure DevOps Services and Jira Cloud first. Azure DevOps Server and Jira Data
Center require separate compatibility investigation. Support multiple named
connections, including separate organizations/sites for the same provider. Other
providers and purely local work items are possibilities, not initial commitments.

The first increment is read-only: configure an optional connection, query work,
inspect details and open the authoritative item in its provider. Connecting an
account does not authorize remote edits, publish private notes, or mutate Git.

### Work Items interface

Add **Work Items** alongside All Projects and Favorites. Follow the existing theme,
Lucide icon policy, accessible tooltips and draggable three-panel layout:

- Left: named connections and saved queries. Candidate queries include Assigned to
  me, Current sprint, Open stories, Linked branches and Unlinked stories. Provider
  queries depend on project/team configuration; link-based filters use Companion's
  local associations. Do not imply that "unlinked" covers items outside loaded results.
- Center: searchable results with provider/connection identity, item ID or key,
  title, type and status. Include paging, loading, empty, partial-result and failure
  states. Distinguish searching cached results from running a new provider query.
- Right: selected item details, description, acceptance criteria, relevant child
  items, linked local projects and branches. **Open Git workspace** opens the linked
  repository for inspection without changing checkout. Provide Open in provider and
  link-management actions; editing and branch creation appear only in later phases.
- Compact toolbar: refresh, connection settings and capability-appropriate actions.
  Status area: connection/result counts, last successful refresh and stale/offline
  indicators. A failure for one connection must not hide another connection's results.

The sample IDs (`ADO #1042`, `COMP-87`, etc.), titles and workflow states in the mockups
are illustrative. Do not bake these values or an assumption that every project has
a Story type, sprint or acceptance-criteria field into the UI.

### Project, branch and checklist associations

Persist explicit local links from a work item to a stable library project ID,
repository identity and full branch ref. A work-item identity combines connection
identity with the provider's stable item ID; retain the display key and canonical URL
separately. A numeric ADO ID or Jira display key alone is not globally unique.
Allow multiple items per branch and multiple branches/projects per item.

Branch names such as `feature/COMP-87-publication`, `bugfix/COMP-92-null-reference`,
`feature/1042-dependency-checks` and `feature/AB-1051-graph` can suggest candidates.
Commit-message references may also supply suggestions. These are hints, not proof:
show the resolved provider, connection and item before explicitly establishing a
link, especially when several connections match. Never create remote links from
pattern detection alone.

Reuse the branch-notes identity and worktree rules: selected and checked-out branches
remain distinct; browsing a linked branch does not switch it. Handle relocation,
rename, deleted branches and branch-name reuse without silently moving associations
or losing notes. Remote deletion or permission loss should mark a link unavailable,
not erase private planning data. Link removal does not delete the remote item.

Display acceptance criteria beside the existing local implementation checklist and
scratchpad. Local task completion and remote work-item status are independent; neither
automatically updates the other. Drafting a story from notes is a later, explicit
export workflow with a preview of the exact selected content and destination.

### Provider contracts and field mapping

Keep normalized models and contracts in Core, provider implementations in
Infrastructure, and connection/query/detail view models in App. Proposed Core types:
`WorkItem`, `WorkItemQuery`, `WorkItemPage`, `WorkItemLink`, connection identity,
provider capabilities and field definitions. Add `WorkItemDraft`, `WorkItemUpdate`
and `WorkItemTransition` only when remote writing is implemented.

An initial `IWorkItemProvider` should expose cancellable Query/Get operations with
pagination, capabilities and field metadata. Keep later write operations behind a
separate capability/contract rather than requiring every provider to support them.
Do not flatten provider-specific fields or workflow transitions into a universal
fixed status enum. Preserve provider states and map broad categories only when known.

Candidate adapters from the supplied notes:

| Area | Azure DevOps Services | Jira Cloud |
|---|---|---|
| Queries | WIQL, followed by bounded item retrieval | JQL with paginated search |
| Content | Process-dependent fields and rich-text descriptions | Configurable fields and rich-text descriptions |
| Later writes | Create/update with provider field validation | Create/update and allowed workflow transitions |
| Conversion | Explicit Markdown/rich-text conversion | Explicit Markdown/Atlassian Document Format conversion |

The supplied examples mention ADO REST 7.1 and Jira REST v3, including enhanced JQL
search. Treat these as implementation research leads, not pinned API contracts.
Verify current endpoints, pagination, scopes, limits, SDK support, field formats and
authentication requirements against primary documentation before implementation:
[Azure DevOps integration documentation](https://learn.microsoft.com/en-us/azure/devops/integrate/)
and [Jira Cloud REST API](https://developer.atlassian.com/cloud/jira/platform/rest/v3/).
The field model must distinguish missing, unsupported and inaccessible content.

### Connections, privacy and offline behavior

This planned feature introduces an additional, opt-in networking scope beyond manual
NuGet checks. Local project discovery, Git inspection and private planning continue
to work without an account or network connection. Start with deliberate refreshes;
background polling, webhooks and automatic synchronization remain deferred.

- Investigate least-privilege PAT/API-token access for a personal prototype and
  interactive Entra/MSAL or supported OAuth flows for distribution. Validate desktop
  feasibility per provider; never embed a confidential OAuth client secret in the app.
- Store credentials through the OS-backed credential-storage policy below.
  Keep only non-secret connection metadata in local JSON. Never put tokens in project
  files, Markdown, repository history or logs. Provide disconnect and credential removal.
- Make caching explicit: cache location, retention and clear-cache behavior need a
  decision before implementation. Cached organizational content may itself be sensitive;
  keep it outside repositories, isolate it by connection and expose last-checked/stale
  state. Clearing a cache must not delete local branch notes or work-item links.
- Render remote descriptions as untrusted content. Sanitize rich text, disable scripts,
  and avoid automatic external-image loads. Do not relax the offline Monaco/Excalidraw
  host policy to accommodate provider content. Open provider links deliberately.
- Bound requests and result sizes; support cancellation, timeout, pagination, expired
  credentials and rate-limit backoff. Do not retry authorization failures indefinitely.
  Keep diagnostics useful without recording tokens or full work-item descriptions.
- Linking an item does not copy its description into published notes or drawings.
  Exporting organizational content to Git requires an explicit content/destination
  preview. Private notes never become public merely because a remote item is linked.

### OS-backed credential storage policy

Design decision: use the operating system's protected credential facilities for
integration secrets. This is planned infrastructure, not an implemented feature.
Windows remains the initial target; define a portable contract now and add native
macOS/Linux implementations when those platforms are supported.

| Platform | Planned storage |
|---|---|
| Windows | Windows Credential Manager as the default secret store. If an SDK token cache or encrypted local payload requires DPAPI, use current-user protection; do not use machine-wide protection by default. |
| macOS | Keychain Services, with application-scoped entries and the platform's access controls. |
| Linux | A desktop secret service/keyring through a supported native adapter, initially investigating Secret Service/libsecret. Evaluate KWallet compatibility explicitly rather than assuming every desktop exposes the same service. |

Introduce an `ICredentialStore` contract independent of UI and provider SDKs, with
read, store/update and delete operations. Infrastructure owns platform adapters;
integration services depend on the contract. Choose maintained libraries and verify
their supported platforms, licensing and security behavior during implementation.

- Store PATs, API tokens, refresh tokens and persisted OAuth token caches in the
  protected store. Keep access tokens in memory when persistence is unnecessary.
  Use an SDK's supported protected-cache integration where appropriate, without
  allowing it to silently create an unprotected disk cache.
- Namespace entries by application, connection ID, provider and account identity.
  Local JSON holds only non-secret configuration and an opaque credential reference.
  Renaming a connection must not lose its credentials or select another account's.
- DPAPI is a protection mechanism, not the application's credential database. If
  used for a file-backed SDK cache, keep only the encrypted payload outside project
  folders, restrict filesystem access, and define atomic replacement and cleanup.
  Never store a plaintext copy or a decryption key beside the encrypted data.
- A missing service, locked keyring, cancelled OS prompt or denied access must be
  visible and actionable. Do not fall back automatically to plaintext JSON, files,
  environment variables, logs or repository configuration. If supported, explicitly
  offer session-only credentials kept in memory, or leave the connection disconnected.
- Disconnect/account removal offers deletion of that connection's stored secrets and
  token-cache entries. Local credential deletion does not imply remote token revocation;
  describe revocation separately where supported. Never clear another connection's
  credentials or unrelated operating-system entries.
- Credentials are not portable project data. Exclude them from repository publication,
  exports, backups produced by Companion and diagnostic bundles. A new machine/account
  should reauthenticate rather than copy a protected credential payload as configuration.
- OS-backed storage protects persisted secrets; it does not make tokens inaccessible
  to the running application or guarantee protection from a compromised user session.
  Minimize secret lifetimes and avoid rendering or logging their values.

Before shipping, test store/read/update/delete, connection isolation, locked/unavailable
stores, denied prompts, token expiry and cleanup. Automated unit tests use a fake store;
platform integration tests use isolated entries and never real user credentials.
Protection of cached work-item descriptions is a separate decision: using a credential
vault does not automatically encrypt ordinary application JSON caches.

### Later remote writes and automation

Story/task/bug creation should begin with a local draft, selected provider connection,
project, type and required fields. Preview the exact remote write before submitting.
Description edits, comments, assignments and status changes must respect the user's
permissions, provider capabilities and available transitions.

Use provider revision/concurrency support where available, otherwise re-read and
compare before updating. Surface concurrent edits for review instead of overwriting
them. Do not blindly retry non-idempotent creates/comments after an ambiguous timeout;
reconcile whether the action succeeded before offering another submission. Do not
queue offline writes in the initial integration.

**Create branch from story** depends on the separate Git branch-management milestone.
Preview the branch name, repository, starting ref and worktree implications, then
record the association after successful creation. Completion reports, commit-reference
drafts and cross-provider dashboards are later proposals; checking off tasks, creating
a commit, or merging a branch must not implicitly transition a remote item.

### Proposed delivery sequence and validation

1. Feasibility and read-only access: choose a first provider, verify authentication,
   discover fields/capabilities, run a paginated query and inspect details.
2. Local associations: project/branch links, candidate suggestions, checklist context,
   unavailable-link handling and explicit navigation into the Git workspace.
3. Story creation: local drafts, selected-note export, format conversion and write preview.
4. Work-item management: descriptions, comments, assignment and workflow transitions
   with concurrency and failure handling.
5. Development workflow helpers: branch creation from items and completion-report drafts,
   after their Git prerequisites are available.
6. Optional unified dashboard: aggregate remote work, local tasks, dependency health and
   repository status while keeping each source's freshness and authority visible.

Before shipping an increment, cover connection identity collisions, provider field
differences, pagination, permission loss, offline/stale results, cancellation and link
round trips. Later writes additionally require conversion, concurrent-update and
ambiguous-retry tests using fixtures or explicitly configured test accounts. Normal
automated tests must not create or change real organizational work items.

The roadmap remains a bridge between planning and local development. Additional
providers, two-way synchronization, workflow administration, hosted collaboration and
a product rename remain open possibilities rather than approved implementation scope.

## Planned: developer overview and connected workflow

Status: additional design notes for later, expanding the optional unified-dashboard
concept above. No dashboard, integration, automation or product rename is implemented
by this design addition. The supplied mockup uses fictional projects, counts and items.

### Product direction

Prioritize the connections between local projects, source control, work items,
dependency health, development notes and visual planning. The intended value is
helping a developer resume work across repositories and tools with useful context.
Local-first operation, editor choice and portable project data remain guiding goals.
Avoid pursuing feature parity with every Git client, IDE or planning service.

Candidate branding from the notes is **Companion**, with the proposed tagline
“Your entire development workflow. One workspace.” Treat this as positioning input,
not an approved rename or a claim that all planned functionality already exists.
VSCodeCompanion remains the working project name. Pricing, licensing and distribution
business model are undecided; a free offering without a Companion account is a
possibility. External providers would still require their own authorized access.

### Developer overview layout

Provide a compact overview destination alongside the existing library and planned
Work Items views. Whether it becomes the default startup view is a later UX decision.
Use the established dark/light surfaces, Lucide icons, keyboard navigation, accessible
labels and semantic colors with text; do not communicate health through color alone.

- Summary cards: Local projects, Assigned stories, Active branches and Vulnerable
  projects. Each card opens the corresponding filtered view and identifies its scope.
- **Continue working**: a selected or recent project/branch card with linked work-item
  identity, title and provider state; local task progress; working-tree summary; and
  dependency-check status. Include a clear **Resume development** action.
- **Needs attention**: actionable rows such as a reported vulnerable dependency, an
  assigned item without a linked branch, or uncommitted working-tree changes. Each row
  explains the finding and opens the relevant project, item or inspection view.
- Refresh and freshness: show source-specific last-checked times, partial coverage,
  failures and offline state. A dashboard refresh must respect each source's existing
  consent/network policy; opening the dashboard does not trigger remote checks.

Define counts before implementation. Local projects means registered library entries;
assigned-story totals must distinguish loaded results from provider-reported totals.
Define an explicit active-branch rule (for example, pinned/recent work contexts), not
all refs or an undocumented inference from Git activity. Count vulnerable projects
once per project, with coverage and stale-result information. Unknown, unsupported,
unchecked and failed checks are not healthy results. A cached clean report should say
what was checked and when, rather than promise that all dependencies are healthy.

Uncommitted changes are normal development activity, not automatically an error.
Distinguish informational reminders from failures and vulnerability findings. Local
checklist progress is independent of remote subtasks and story completion; never derive
a provider's Done state from “5 of 5 local tasks.”

### Resume context and end-to-end workflow

A saved work context should reference stable project/repository identities, an explicit
branch ref and optional work-item links. Reuse the branch-link lifecycle rules for
relocation, worktrees, renamed/deleted branches and branch-name reuse. Preserve local
notes and tasks when a provider is unavailable. Selection alone never changes checkout.

Initially, Resume development should open the project's configured editor and make
the associated Git workspace/notes available. Clearly show the actual checked-out
branch. If it differs from the saved context, offer inspection or a separate deliberate
switch action once branch management exists. Do not silently checkout, stash, discard
changes, run repository scripts, or update a remote item. Restoring IDE tabs, terminals
and running processes is a separate future investigation, not part of this action.

The proposed connected workflow is:

1. Retrieve assigned work from an explicitly configured Jira or Azure Boards connection.
2. Associate the item with a registered local project.
3. Select an existing branch, or explicitly create one after branch management ships.
4. Preview selected acceptance criteria as a private implementation checklist, retaining
   provenance and task identity without silently replacing existing local tasks.
5. Launch the configured editor and resume local development.
6. Inspect commits, changes and dependency-health reports with their freshness visible.
7. Explicitly publish selected technical notes to the repository using the existing
   preview and checkout safeguards; organizational content is not exported implicitly.
8. Review and explicitly submit a remote work-item update when that capability exists.

These are independent, recoverable actions rather than one transaction or automatic
pipeline. A failed provider request must not prevent local editing, lose notes, or
cause a Git action to be retried. An item being linked, committed or merged is not
permission to publish notes or transition the external workflow.

### Incremental delivery and open decisions

Start an eventual overview with existing local library, Git, task and dependency
snapshots. Add remote cards only after read-only providers and durable associations
exist; do not display fictional remote metrics as working features. Aggregate through
application services rather than duplicating provider/Git logic in view models.
Bound refresh concurrency, retain per-source results on partial failure, and avoid
turning startup into a full-library scan plus network synchronization.

Before implementation, decide startup behavior, recency/pinning rules, active-branch
semantics, context persistence, attention ordering and whether reminders can be
dismissed or snoozed. Validate empty/offline/partial states, duplicate linked items,
stale dependency data, missing projects/branches, worktree conflicts, keyboard access
and the guarantee that Resume does not modify repository or provider state implicitly.

### Competitive research notes (unverified)

The supplied material names GitKraken, CodeDeck, JetBrains IDEs, Atlassian for VS Code,
HexOps and Dev Dashboard as comparison leads. Preserve them as a future research list,
not as validated claims about current capabilities, pricing or missing features.
The supplied feature matrix has empty cells and uses an older Companion baseline;
do not turn it into a scored comparison or treat unverified capabilities as absent.

Before public positioning or pricing decisions, verify current primary documentation,
edition restrictions, licensing and relevant workflows through dated research and,
where useful, hands-on checks. The supplied numerical product ratings are subjective
opinions, not market measurements or acceptance criteria. The proposed differentiation
is a hypothesis about useful connected workflows; uniqueness has not been established.

## Planned: Git tags and release context

Status: future scope; not implemented. Tags extend repository inspection and release
navigation. This plan does not create tags in Companion's own repository or authorize
automatic tagging, checkout, pushing or release publication.

### Read-only tag inspection and comparison

- Add a searchable Tags section alongside local and remote branches. Distinguish
  lightweight and annotated tags; show the resolved target commit and, when available,
  annotation, tagger and tag date. Do not present the commit author/date as tag metadata.
- Show tag labels on loaded commit-graph rows, with overflow handling for multiple
  refs. Selecting a tag inspects its history, files and changes without switching the
  current checkout or changing which branch owns editable notes.
- Reuse the comparison UI for tag-to-tag and tag-to-branch comparisons, including
  changed-file selection and full-file diffs. Resolve full refs to object IDs before
  loading so a later ref change cannot silently retarget an in-progress inspection.
- Distinguish tags from similarly named branches using full refs (`refs/tags/...`).
  Handle missing targets and tags that do not resolve to commits explicitly rather
  than trying to display them as ordinary commit history.
- Display local tag availability only; it does not establish that a tag exists on a
  remote. Refresh remains local until explicit remote operations are implemented.
  Do not fetch implicitly to populate the tag list.

### Later tag management

After Git write operations are established, offer explicit creation of annotated
release tags such as `v0.6.1`. Preview the repository, exact target commit, tag name
and annotation before creation. Validate the ref name and reject an existing tag;
never replace it as a side effect of ordinary creation. Keep local creation and
pushing to a selected remote as separate actions.

Checking out a tag is a separate deliberate operation with a detached-HEAD explanation.
Inspection must never trigger it. Reuse worktree and working-change safeguards from
the branch-management design rather than introducing a second checkout workflow.

Moving or deleting tags, signing and signature verification, remote tag discovery,
push/delete operations and hosted release publication are later increments. Distinguish
an annotation or embedded signature from a verified/trusted signature. Published tag
replacement needs its own explicit design; do not add a force option by default.

### Release context and Companion's own versions

Use tags as navigation anchors for release comparisons, summaries and published
technical notes. Notes viewed through a tagged commit remain historical, read-only
repository content; tagging does not publish private branch notes. Drafting a release
summary should be explicit and distinguish code changes from local task progress.

For Companion itself, a future release procedure can associate versioned builds with
an annotated tag on the exact source commit. Keep application version, Git tag, built
artifact and any hosted release distinct, and record their relationship. Creating a
tag alone does not prove that tests passed or that an artifact was built from it.

### Delivery and validation

1. Read-only tag enumeration, metadata, graph labels and inspection.
2. Tag comparisons and navigation to historical files/notes.
3. Explicit local annotated-tag creation after Git management prerequisites.
4. Separately scoped signing, remote publication and richer release tooling.

Cover lightweight/annotated tags, multiple tags on one commit, branch/tag name
collisions, nested tag targets, non-commit targets, missing objects, externally moved
or deleted refs and large tag sets. Later creation tests must verify duplicate-name
rejection, the exact target commit, and absence of implicit checkout or remote writes.


### Notes import increment (0.7.0)

The branch-notes pane now offers Publish and Import. Import previews the private local
scratchpad/checklist against the selected local branch's published working-tree document
using Monaco. Explicit Replace local notes replaces both sections, retaining task IDs
and completion states. It is not a merge, background sync or historical import.

Require that the notes branch is currently checked out. Reuse publication path checks,
metadata/ref validation, UTF-8 and size limits, conflict checks and HEAD capture. Before
applying, reread the source and reject changed content or checkout. Also compare the
local editor and persisted notes with the preview baseline. Save before changing the
editor; failed persistence leaves the current notes visible and unchanged.

Before replacement, retain a uniquely named `.before-import-<id>.json` recovery copy
beside the private branch-notes JSON, even when the original notes are empty. Subsequent
autosaves do not replace this copy. The import result exposes its full path. Recovery
UI, retention/pruning and automatic three-way reconciliation remain deferred; recovery
files may accumulate and should be treated as private notes. Imports write only local
Companion storage, never repository files or Git refs/index.

Local replacement is serialized and atomic within the store. Source, checkout and local
baseline checks are optimistic checks, not a transaction with external programs; an
external writer can race the final check. After successful import, close/reopen the dialog
for a new operation. Import UI is modal and blocks closing during an active replacement.
Tests cover source/checkout changes, local changes, recovery survival after autosave,
failed oversized replacement, task identity, preview-only behavior and repeated actions.

## Planned: development knowledge management

Status: long-term design workstream, recorded from the supplied Obsidian-inspired
notes and mockups. This is part of a potentially multi-month roadmap, not a delivery
estimate or a commitment to implement every concept. Knowledge joins projects, Git,
tools, dependency health and work items as an organizing pillar. The focus is knowledge
about software projects, with portable documents and links to development context.

Existing branch scratchpads, checklists, explicit Markdown publication/import and
read-only Monaco previews are the foundation. They do not yet constitute a general
Markdown editor, documentation index, knowledge graph, journal or vault integration.
Build on these capabilities incrementally while keeping current workflows usable.

### Portable Markdown and structured documents

- Explore Markdown viewing/editing with explicit save state, external-change detection,
  recovery and safe rendering. Keep repository documents and private planning clearly
  distinguished; opening a document does not publish private content.
- Add optional versioned metadata for document type, stable identity, project association,
  branch ref, status, dates and tags. YAML frontmatter is a candidate format for general
  documents, not a replacement silently applied to existing published branch notes.
- The current notes codec uses a versioned HTML-comment header and stable task IDs.
  Define migration and compatibility before introducing another format. Preserve unknown
  metadata and user content; malformed or unsupported versions remain readable without
  being silently rewritten. Bound parsing and avoid executable YAML extensions.
- Markdown files remain authoritative for published document content. A derived search
  index must be rebuildable; adopting metadata does not approve a SQLite migration or
  replace the current JSON stores for private application state.
- Candidate document templates include architecture decisions, bug reports, technical
  debt, feature proposals, release plans and project roadmaps. Preview destinations and
  generated content, assign identities without collisions and never overwrite existing
  documents merely because a template was selected.

The sample `ADR-004` document and decision-board cards are illustrative. Their statuses
and decisions, including “SQLite migration” and “Plugin architecture,” are not accepted
architectural changes to Companion.

### Documentation indexing, links and backlinks

Index explicitly configured repository documentation and, optionally, a personal
knowledge folder. Candidate settings are Default Markdown editor, Personal knowledge
vault, Index repository Markdown, Resolve internal links and Include personal vault in
global search. The personal-vault search option should be off until explicitly enabled;
`K:\Knowledge\Development` in the mockup is an example, not a configured directory.

Prefer standard relative Markdown links in published documents. Define heading links,
document identity, duplicate filenames, case differences, renames, deleted targets and
links crossing project boundaries before supporting backlinks. Optional wiki-link
compatibility can follow; publishing must not require a proprietary editor syntax.
Keep parsed references separate from confirmed project/branch/work-item associations.

Bound indexing by allowed roots, file types, sizes and exclusions; handle inaccessible
paths and filesystem links deliberately. Use incremental refresh with a rebuild option,
surface stale results and avoid whole-disk scans. An index must not execute document
content, fetch remote embeds, expose excluded/private folders or publish indexed text.
Resolve links to allowed local documents or deliberate external navigation, never shell
commands derived from a Markdown link. Cached personal or organizational content must
retain its source/privacy classification and have a clear removal policy.

### Quick navigation and command palette

Provide fuzzy, keyboard-accessible navigation across available projects, documents,
branches and linked work items, with result type and origin clearly shown. Commands
and searchable entities may share a palette but must remain distinguishable. `Ctrl+K`
is a candidate shortcut; check conflicts with text editing, Monaco and platform
conventions before choosing the final binding.

An initial palette can ship independently using existing local actions: open project,
open Git workspace, open terminal, inspect dependencies and preview note publication.
Reuse existing commands and their availability checks. Selecting a consequential action
opens its normal review flow; the palette must not bypass publication previews, trigger
network requests just by searching, or expose not-yet-implemented commands as working.
Preserve focus on dismissal and support keyboard selection, screen readers and i18n.

### Development knowledge graph

Offer a project-centered graph with bounded expansion and filters before attempting a
global graph. Candidate node types are projects, documentation/architecture decisions,
work items, Git branches/commits, components/packages and local tasks. The mockup's
nodes and relationships are illustrative, not data already inferred by Companion.

Use typed relationships with provenance, for example:

| Relationship | Evidence or source |
|---|---|
| Project contains component | Discovery snapshot |
| Branch implements work item | Explicit confirmed association |
| Commit references work item | Parsed reference, labeled as a reference rather than proof of completion |
| Document describes architecture | Document metadata or an explicit link |
| Project depends on package | Dependency snapshot with coverage and freshness |
| Task blocks task | Explicit task relationship, requiring its own future model |

Selecting a node opens the corresponding inspection/document/item view; it does not
switch checkout, change a status or run a project. Display edge meaning, unresolved
references and freshness. Use labels and shapes/icons as well as color, and provide
an equivalent searchable list for accessibility and dense graphs.

The knowledge graph is not the Git commit DAG. Use a separate layout strategy with
bounded node/edge counts, stable positioning and cancellation. Share drawing/export
primitives only where useful; do not force both graphs into one layout algorithm or
introduce a general-purpose graph framework before the concrete views justify it.

### Structured tables and Kanban views

Explore sortable/filterable tables and boards derived from document metadata. An
architecture-decision board might group Proposed, Accepted and Superseded documents;
other schemas could cover technical debt or release planning. Start read-only. Define
which fields a card move would change before introducing write-through editing, and
apply normal save/conflict safeguards. Board state must not become a second conflicting
authority for the underlying document or silently transition an external work item.

### Developer journal and saved context

Start with optional dated Markdown entries for development notes and next-session tasks.
Use local calendar dates with explicit timezone handling. The supplied journal's times
and events are examples based on discussion, not collected application history.

If activity summaries are later added, make recording opt-in, local and transparent.
Specify event sources, retention, pause/clear controls and export behavior first. Record
only supported application events or explicitly requested repository observations; do
not infer coding time, monitor keystrokes, capture editor contents or treat diagnostic
logs as consent to track work. Distinguish observed events from manually authored notes.
Weekly summaries should be reviewable drafts, never automatic remote reports.

Saved layouts and working contexts can complement the previously planned Resume
development workflow. Persist stable references and optional panel layout, tolerate
missing documents/projects, and restore context without implicit checkout or execution.
Restoring other applications' internal sessions remains a separate investigation.

### Canvas interoperability and external editors

Study JSON Canvas as an interchange option for editable spatial diagrams; evaluate
its current specification, licensing and round-trip behavior before adopting it.
Keep format roles distinct: Markdown for documents, Mermaid for text-based diagrams,
SVG for derived static exports, JSON Canvas for spatial document/link layouts, and
`.excalidraw` for the already planned Excalidraw editor's native drawing data.

Do not assume these formats convert losslessly. Preserve editable originals, disclose
unsupported elements and keep exports separate. Begin with a bounded interoperability
prototype rather than another full canvas editor. The architecture-canvas mockup does
not change the application's established dependency direction or replace the Git graph.

Allow Obsidian or another user-selected application to open documentation through the
existing safe launch approach. Obsidian installation/accounts must not be required for
core knowledge features. Verify supported launch arguments/URIs and standalone-file or
vault behavior against the installed version; the supplied release claims are research
leads, not implementation guarantees. Do not modify another editor's vault settings or
enable its plugins automatically.

### Delivery stages and research boundaries

1. Foundation: Markdown document workflow and optional early command palette for
   existing commands; preserve the current publication/import formats.
2. Metadata and indexing: versioned schema, bounded project documentation discovery
   and searchable results with source/privacy information.
3. Navigation: internal links/backlinks, broader quick switching and document templates.
4. Planning views: project-centered knowledge graph, read-only tables/boards and an
   optional manually authored journal. Order these based on actual usage.
5. Interoperability: external-editor integration, canvas exchange and optional saved
   contexts, each following a focused feasibility prototype.

Before each stage, define acceptance criteria and test malformed documents, encoding,
duplicate identities, moved/deleted links, external edits, index rebuilds, exclusions,
large collections, accessibility and preservation of private content. Deferred features
remain deferred until their prerequisites and a bounded implementation scope are chosen.

Obsidian, Logseq, Dendron, Notion, Joplin, Linear, Excalidraw and Mermaid are inspiration
and research targets from the supplied notes. Verify current capabilities and licenses
before selecting dependencies or claiming compatibility. A third-party plugin ecosystem,
cloud sync, collaboration, generic notebook parity and automatic activity collection are
not approved by this addition. This workstream does not commit a delivery date or expand
the next implementation task to encompass the entire knowledge-management roadmap.

## Planned: federated engineering context and MBSE integration

Status: exploratory future scope from the supplied MBSE discussion. Adopt useful
traceability and model/view separation principles without claiming MBSE compliance or
building a standalone lifecycle-management platform. Engineering features should be an
optional project/workspace capability; ordinary project discovery and launching must not
require requirements documents, provider connections or an engineering process.

### Authority and ownership

| Information or responsibility | Authority | Companion's role |
|---|---|---|
| Source, test definitions and versioned documentation | Git repository | Inspect, navigate and explicitly edit through established workflows |
| Requirements | Existing work-item/requirements provider or repository documents | Resolve the configured authority; display and trace |
| Stories, bugs, team tasks and sprint state | ADO/Jira or existing provider | Query and display first; later explicit supported updates |
| Models and interfaces | Repository artifacts or external modeling tools | Read supported formats, visualize and link to the originating tool |
| Architecture decisions and shared traces | Repository documents or provider relationships | Index and resolve without duplicating authoritative relationships |
| Test executions and build/deployment results | CI/CD or test provider | Show evidence, revision, scope and freshness |
| Code hosting and review | GitHub, ADO, GitLab or existing host | Optional provider integration; host remains authoritative |
| Package/advisory information | Registries and advisory feeds | Analyze supported snapshots with coverage and checked time |
| Private notes, preferences and working context | Local Companion storage | Maintain and recover; publish only through explicit actions |
| Communication and meetings | Existing communication/calendar tools | Optional external navigation/sharing; no replacement service |

This clarifies the earlier developer-control-center vision: presentation and integration
belong to Companion; shared authoritative data belongs to existing tools and the team.
The existing App/Core/Infrastructure dependency direction remains unchanged. A future
local SQLite index is possible only if justified separately; shared-data indexes and
caches must be rebuildable, while private notes require independent backup/recovery.
No local database is synchronized as a new team system of record.

### A lightweight digital thread

Extend the planned knowledge model with explicit, typed links between requirements,
architecture decisions, components/interfaces, work items, branches/commits, dependencies,
test definitions, execution evidence and releases. Keep one resolved entity usable across
tables, graphs and reports; views must not create duplicate records. Keep Git topology
and semantic engineering relationships distinct.

Candidate relationships include refines, planned by, implemented by, described by,
verified by and depends on. Define their direction and meaning before implementation.
Separate a test-definition link from evidence of a passing execution: neither a linked
test, completed story, merged branch nor a referenced commit proves a requirement verified.
Preserve the source, revision, retrieval time and explicit/inferred status of each link.
Inferred links require review before becoming authoritative assertions.

Use fully scoped identities: provider instance/organization, project and item ID;
repository identity and commit/object ID; document identity and revision; test framework,
suite and test identity as appropriate. Short examples such as `ado:1042` or a method name
are not globally unique. Handle repository moves, worktrees, renames, duplicate IDs,
deleted artifacts, inaccessible providers and unresolved cross-repository links explicitly.
Do not automatically reconcile conflicting assertions from different authorities.

Consume existing provider relationships before proposing new repository trace records.
If a team opts into additional portable artifacts, investigate requirements, decisions,
architecture, verification plans and traces under `.companion/` or an existing docs root.
The supplied filenames, JSON structures and YAML examples are conceptual, not an approved
schema. Define versioning, ownership, stable IDs, unknown-field preservation and migration
before writing files; retain current branch-notes format compatibility. Use normal Git
review/merge workflows, with explicit writes and no automatic stage, commit or push.

### Engineering views and evidence

- Requirements matrix: requirements, linked work items, implementation references and
  verification evidence, with filters for missing links and incomplete evidence.
- Impact exploration: navigate known relationships from a changed interface, component
  or requirement. Describe results as potentially affected artifacts, not an exhaustive
  analysis or proof that unlisted artifacts are unaffected.
- Architecture and decisions: component/interface views, ADRs and optional links to
  risk registers, mitigations, functional decomposition and behavioral diagrams maintained
  in existing tools or repository documents.
- Release/baseline report: resolve a selected tag to a commit and associate versioned
  requirements, documents, dependency snapshots and test evidence with that revision.
  Preserve the resolved commit even if the tag later moves. A Git tag alone does not freeze
  remote requirements, test results or advisory data; record provider revisions, timestamps
  and permitted evidence snapshots, or explicitly report that historical data is unavailable.

Any coverage percentage must show its denominator, included requirement set, evidence
policy and excluded/unknown items. Distinguish passed, failed, pending, stale, not linked
and unavailable. Bind execution evidence to its tested commit, environment and run where
available; do not apply today's passing tests to an unrelated release. Reports summarize
available evidence and limitations, not regulatory certification or guaranteed readiness.
All requirements, counts and test results in the supplied examples are illustrative.

### Delivery boundaries and validation

1. Define a small relationship vocabulary and scoped identities alongside the planned
   documentation index and work-item adapters. Start with existing local artifacts.
2. Add read-only trace navigation and a requirements matrix for one bounded source/schema,
   including unresolved-link handling and visible provenance.
3. Integrate a selected test/CI evidence source and revision-aware baseline reports.
4. Explore external model adapters only after a concrete workflow justifies them.

Research SysML v2, UML, ReqIF, OSLC, C4, Mermaid, JSON Canvas and SPDX/CycloneDX for their
respective modeling, interchange, linking, visualization or dependency roles. Verify
current specifications, licenses, provider capabilities and round-trip limits before
adoption; these names do not promise compatibility. Enterprise Architect, Cameo, Capella,
DOORS Next, Jama, Papyrus and Structurizr are workflow research leads, not dependencies.
Formal simulation, digital twins, model execution and model-driven code generation are
outside the planned product scope.

Validate identity collisions, cycles, broken links, conflicting sources, permission loss,
offline/stale data, changed tags, mismatched test revisions and bounded large-graph queries.
Exports and caches must preserve the existing privacy and provider-access boundaries;
personal notes must not enter shared reports implicitly. Provider writes and CI triggers,
if later scoped, need explicit targets and normal review/concurrency safeguards.

Every proposed feature should answer: which system owns the data, can one developer adopt
it independently, and does it require the team to deploy another service? Reconsider designs
that introduce mandatory shared infrastructure. Real-time collaboration, centralized policy
enforcement and organization-wide reporting are not implied by local aggregation; they
depend on existing providers and access. This addition records direction, not a delivery
date or authorization to implement all engineering features next.
