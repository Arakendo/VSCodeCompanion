# VSCodeCompanion

A local project library built with .NET 10, Avalonia, and CommunityToolkit.Mvvm. The [design document](DESIGN.md) defines scope and architectural decisions.

See [project documentation](docs/README.md) for architecture decision records (ADR),
architecture reviews (AR), templates and planning conventions.

## Preview 0.7.8

The embedded viewer now receives translated source/Before/After accessibility labels
from the same resources as the desktop UI, while keeping code and diff panes LTR.
Automated checks reject duplicate resource keys, English/Arabic key mismatches and
missing literal resource references. Monaco's internal messages remain separate work.

Native Arabic review identified crowded column headings and clipped compact actions.
Name/Technology headings now remain in their columns; compact Git and terminal/Explorer
actions use Lucide icons with translated tooltips. Debug builds also support a
[pseudo-language for text-expansion checks](docs/LOCALIZATION.md). Arabic remains a preview.

Batch-check and Git-refresh progress, cancellation/failure messages, launch-save feedback
and App-owned depth/import validation now use English/Arabic resources. Stored report
warnings and provider diagnostics remain unchanged. Native Arabic review, Monaco's built-in
UI and structured downstream error presentation are still outstanding.

Git overview and commit-file browsing now have localized labels and status messages.
Overview change codes, upstream counts and file-type annotations are translated at the
presentation boundary. Preview error handling uses explicit state rather than English
text matching. Remaining gaps are tracked in [AR-0001](docs/AR/AR-0001-localization-coverage.md);
Arabic remains a preview pending generated-message cleanup and native/linguistic review.

Notes publication/import and Git comparison dialogs now use English/Arabic resources.
Comparison modes keep their original internal values. Companion's viewer toolbar and
fallback messages are localized; source text and published Markdown are not translated.
Publication/import action rows wrap at narrow widths and retain explicit write-action
labels. Git overview/file browsing, some technical messages and Monaco's own built-in UI
remain incomplete; Arabic still needs human translation and native usability review.

English/Arabic resources now cover Git workspace controls, branch/history summaries and
note-save messages, plus dependency-window explanations, check statuses, severity labels
and shared health badges. The workspace shell and graph stay LTR; note inputs support RTL
when Arabic is selected. Repository data and diagnostic bodies remain unchanged.
Comparison/publication dialogs, viewer controls and some technical messages remain for
later passes. Arabic translation and native usability review are still outstanding.

Localization now also covers Components, Manage Project and Logs window controls, folder
pickers, project availability/freshness labels, favorite actions and compact Git summaries.
Raw diagnostic content and repository data remain unchanged. Settings reserves a scrollbar
gutter so fields no longer overlap it. Git workspace, dependency reports and remaining
technical status/error messages are still being migrated; Arabic remains a preview.

The first localization slice adds English and an Arabic preview for the main library and
Settings labels, tooltips and accessible names. Under **Settings → Language**, choose
System default, English or العربية. The language changes immediately; save settings to keep it for the next launch. Pane positions remain
unchanged; localized text uses its own reading direction. Regional number/date settings
and internal filter values remain independent of the selected UI language.

Arabic is not complete: remaining windows, detailed status/error messages and Monaco's built-in
UI still need migration and translation review. The Settings screen explicitly identifies
this preview coverage. Language resources are XML-backed `.resx` files bundled with the app.

Branch notes now support **Import** from the current working tree. Review local versus
repository notes in Monaco, then explicitly **Replace local notes**. Import retains a
unique local recovery JSON file and shows its path; later autosaves do not overwrite it.
The notes branch must be checked out, and changed previews or conflicts require review
again. This replaces the scratchpad/checklist, preserving task IDs; it is not an automatic
merge. Repository files, staging and commits remain untouched.

Git changes, commit patches and file previews now use an offline Monaco viewer.
Patches have green/red line backgrounds, gutter bars, an overview ruler and previous/next
change buttons. File previews use syntax highlighting. The code icon switches to plain text.
Comparisons now include a changed-file picker and complete before/after file diffs.
Monaco shows side-by-side panes, switching to inline below 700 pixels. Use Full patch
to return to the combined patch. Commit View diff opens this comparison directly,
including root commits. All views remain read-only.

File contents load on selection, up to 128 KiB per side. Binary/non-UTF-8, oversized,
symlink and conflict files show an explanation. Untracked files and submodules remain
excluded. Commit/index versions use pinned Git blobs; working files are read when
selected, so refresh after changes made by another tool. No checkout, filters or scripts run.
Windows needs the Microsoft Edge WebView2 Runtime for Monaco; plain text remains available if it cannot load.

Building from source also requires Node.js 22+ and npm. The .NET build bundles pinned web
dependencies from `web/monaco/package-lock.json`; first build downloads them. To restore
them explicitly, run `npm ci --ignore-scripts --prefix web/monaco`, then build normally.
Run viewer tests with `npm test --prefix web/monaco`. Released packages include all editor
assets and do not need Node.js, npm, or a CDN connection.

Project details keep Git and dependency summaries compact. Git buttons share one
aligned row; Cancel temporarily replaces Refresh during a check. Components — View
and Manage project — Edit open separate resizable windows. Display name, Locate folder,
removal and scan/launch timestamps live in Manage project. Edits stay attached to the
original project even if the main selection changes. Launch settings is the gear
beside Open in VS Code. Folder problems and Git errors remain visible when present.

Search, project actions, filters and sorting live in the compact top toolbar.
The search icon becomes a clear button when text is entered; clearing keeps the field focused.
Logs opens a separate, resizable window for current notices and local diagnostics;
an indicator appears on the button when a notice is present. Refresh logs reloads
the stored entries, while current activity updates live.

The desktop app discovers real projects under configured source folders, initially `K:\Source`. It supports search, technology filters, sorting, favorites, display names, manual project addition, and library removal with exclusions. Press Ctrl+F to focus search; use Tab and the arrow keys to navigate.

Settings provide source folders, exclusions, depth, and Dark/Light/System appearance. Click Save settings and refresh to persist settings. Favorites and display names save immediately. Removing a project never deletes files; automatic descendants are excluded while manually added descendants remain.

Discovery only reads source folders. After discovery, separate background checks read local Git status. The app does not run repository scripts, restores, builds, fetches, or Git write operations.

## Git status

**Git overview** in the details panel opens a read-only window with staged, modified,
untracked and conflict counts; changed paths (including rename sources); upstream
ahead/behind counts; the latest commit; and up to 30 recent commits. Refresh and Cancel
apply only to that window. One overview window is reused per project.

Upstream comparison uses locally known history; the app does not fetch. No upstream,
detached HEAD, unborn branches, unavailable comparison and partial history are explicit.
The overview permits 30 seconds per command and serializes manual reads separately
from background checks. Output remains bounded and cancellation terminates processes.
Up to 5,000 changed paths are displayed, with a warning if truncated. Individual
untracked files are counted in the overview; background counts can group untracked
directories and therefore say “entries.” Submodule status is summarized at its path.
One file can be both staged and modified, so these counts should not be added together.
Status and history are sequential snapshots; repositories may change between them.

Project rows show the branch and working-tree summary. The details panel shows the check time and any error. Tracked changes, untracked files, conflicts, detached HEAD, and no-commit state can coexist; Git filters match those independent properties. Clean status uses muted green, changes use amber, and unavailable or unchecked status stays neutral.

Checks run after discovery and when the app regains focus, skipping cached results younger than 30 seconds. Refresh Git forces a new batch; Cancel Git stops it. At most four checks run at once, with the selected project and currently realized rows prioritized at batch start. A superseded refresh waits for cancelled processes to exit and cannot publish old results into the new batch.

The reader uses the installed Git executable with porcelain v2 and NUL-delimited records. Each check has a ten-second timeout and output limits (4,194,304 stdout characters and 65,536 stderr characters). Timeout, trust, missing-tool, and malformed-output errors appear as unavailable, never clean. Some large repositories may need a manual retry after timing out.

Optional Git locks and filesystem-monitor hooks are disabled. Companion never changes `safe.directory`, prompts for credentials, or fetches. Git results stay in memory and are not written into the JSON library. Closing cancels background work and waits for process cleanup before the window closes automatically.

## Project actions

Open the selected project in VS Code (or a configured editor), a terminal, or Explorer. Launch requests validate the folder and report missing tools with a Launch settings action nearby. The last-opened time is saved after the operating system accepts a launch request; it does not indicate the tool finished loading.

Launch settings accept an absolute editor `.exe` path, or an empty value to locate VS Code automatically. VS Code opens a new window; another editor receives the project folder as its sole argument. Shell scripts and command wrappers are not accepted as editor executables. Save settings before using a new preference.

Automatic terminal selection uses Windows Terminal when available and PowerShell otherwise. Explicit Windows Terminal selection reports a missing installation. Project paths containing semicolons use PowerShell directly because Windows Terminal treats semicolons as command delimiters. The shell starts without a profile and inherits the project working directory; Companion never constructs shell command text from a path.

Copy path places the selected path on the clipboard. Locate folder updates an existing library entry to an accessible folder without moving files. It preserves the stable ID, display name, favorite, and last-opened time, rejects destinations already in the library, and explicitly registers the destination even outside source roots. A missing original location is therefore repairable.

## Local storage and recovery

User metadata is stored in `%LOCALAPPDATA%\VSCodeCompanion\library.json`; disposable detection results live in `discovery-cache.json`. Writes are serialized and use temporary files plus atomic replacement, with the previous metadata retained as `library.json.bak`. Corrupt metadata opens in read-only mode with a Restore backup action when a valid backup is available. Recovery preserves the original file. A newer schema is never overwritten.

The app allows one instance per Windows session to prevent concurrent writers. A second launch exits; activating the existing window is deferred. Closing waits for active saves and launches, cancels discovery and Git checks, then closes automatically. Previously saved projects remain launchable during discovery.

Scans publish partial results, retain missing/inaccessible entries and existing metadata, and can be cancelled. Default bounds are three discovery levels, three component levels, 20,000 discovery directories, 1,000 component directories per project, 10,000 component entries per project, and 5,000 entries per directory. Limit warnings mean component results may be incomplete. Add deeper or excluded projects explicitly when needed.

## Build and run

Install the .NET 10 SDK (10.0.404 or a later patch in the same feature band).

```powershell
dotnet restore VSCodeCompanion.slnx --configfile NuGet.Config
dotnet build VSCodeCompanion.slnx --no-restore
dotnet test VSCodeCompanion.slnx --no-build
dotnet run --project src/VSCodeCompanion.App --no-build
```

NuGet requires network access during restore. The running application makes network requests only for manually requested dependency-health checks; it has no telemetry. Package lock files capture the resolved dependencies; use `dotnet restore --locked-mode --configfile NuGet.Config` in CI.

## Dependency health (.NET)

Dependency findings use prominent Lucide badges: red shields for vulnerabilities,
blue upward arrows for updates, amber triangles for incomplete checks, and green
checks for complete reports with no findings. Concurrent states remain visible
together. Labels accompany the colors in both themes. Failed/cancelled checks
use an amber warning beside their status; retained reports keep their check time.

Select a .NET project, open **Review dependencies** in its details, then click **Check dependencies**. The separate window lists resolved versions, direct/transitive relationships, component paths, latest stable updates for direct packages, and vulnerability severity with clickable advisories. Completed counts appear on the project row. Findings are reports only; Companion never restores, upgrades, or executes project build logic.

Coverage is limited to discovered `.csproj`, `.fsproj`, and `.vbproj` components. The checker reads each project's existing `obj/project.assets.json` (schemas 3/4), falling back to `packages.lock.json` (schemas 1/2) when assets are absent. Missing, invalid, inaccessible, oversized, or apparently stale snapshots produce incomplete results. Custom intermediate-output paths, `packages.config`, SDK/runtime vulnerabilities and non-.NET ecosystems are not covered yet. Imported build inputs cannot be fully validated without evaluating the project; results describe the resolved snapshot, not a guaranteed current dependency graph.

Manual checks download NuGet.org's public vulnerability feed for local matching. Direct-package IDs are sent to NuGet.org for version lookups, including IDs not hosted there. Private registries and credentials are not used. Stable versions may include major or incompatible upgrades; availability is not an upgrade recommendation. No source, lockfile, or project-path upload occurs.

Checks are serialized, cancellable, and bounded by two minutes, 25-second HTTP requests, 16 MiB responses/snapshots, 200 components and 20,000 package records. Feed/version responses are cached in memory for 30 minutes; completed reports are saved in the local discovery cache between sessions. The window shows the last successful check time, and failures retain previous results with an explicit error. Counts deduplicate vulnerable package/version pairs and direct package IDs with updates; component rows preserve their individual context.

## Structure

- App: Avalonia views, view models, and dependency injection composition.
- Core: project and Git models, with no UI or operating-system dependencies.
- Infrastructure: bounded filesystem discovery, atomic JSON storage, executable discovery, process launching, and Git status parsing, referencing Core.
- Tests: library behavior, project actions, temporary Git repositories, cache freshness, concurrency, refresh replacement, and headless window bindings. A test-only process probe verifies parent/child termination and output limits.

## Icons

Application icons use the bundled official [Lucide](https://lucide.dev) SVG subset from `lucide-static@1.87.0`. Its ISC license is in `src/VSCodeCompanion.App/Assets/lucide/LICENSE` and is copied into build output. The small icon control renders only the path and circle primitives used by this fixed subset. It does not load arbitrary SVG files.

## Windows package

Extract the complete ZIP and run `VSCodeCompanion.App.exe`. The x64 .NET runtime is bundled; no SDK or separately installed runtime is required. VS Code and Git are separate optional tools. This preview is unsigned.

Build a fresh package with `./scripts/Publish-Windows.ps1`. It restores locked dependencies, builds and tests Release, publishes without trimming, includes dependency notices, and writes a ZIP with a SHA-256 sidecar. Existing output is never deleted or overwritten automatically.

Local diagnostics are under `%LOCALAPPDATA%\VSCodeCompanion\logs`: two files capped at 256 KiB each. They record lifecycle events and application notices, which may include local paths, but do not dump manifests or environment variables. Log failures never block application work.

See [release notes](RELEASE-NOTES.md) for validation and remaining checks.



Use the refresh icon beside **Components** to inspect that project and check its supported dependencies. **Check all projects** runs across the entire library, regardless of search/filter settings, with progress and cancellation. NuGet is currently supported; other technologies show **Not supported**, and mixed projects show incomplete coverage. Saved snapshots display the original check date and **May be stale**. No network checks run automatically on startup.


### Git workspace preview (0.4.0)
Open **Git workspace** from the project details. Select a local or remote branch and click **Inspect selected branch** to browse its ancestors without switching checkout. The header always names the checked-out branch. History includes a native commit graph, commit metadata, and 100-commit increments up to 2,000 commits. Loading more re-reads a bounded prefix from the captured tip; Refresh captures updated refs. The graph follows the inspected branch's ancestry, not every unmerged branch simultaneously. Bottom edges continue toward unloaded parents.

Local branches have an autosaving scratchpad and editable checklist, stored outside the repository in `%LOCALAPPDATA%/VSCodeCompanion/branch-notes`. Notes are associated with project ID and branch name; externally deleting/recreating the same name will reuse its notes. Notes are retained after branch deletion, but archive/reattach UI is deferred. Save errors remain visible and prevent workspace closure or switching the notes editor. Remote refs and detached HEAD have no editable notes. Existing **Git overview** still provides working-tree changes.

This first increment does not implement branch writes, historical files, diffs, comparisons, merge assistance or SVG export. These are documented in DESIGN.md. UI has been exercised in headless tests; native visual QA remains pending.


### Commit inspection (0.4.1)
In Git workspace, select a commit and choose **Browse files / patch**. Open folders with **Open selected**, navigate back with **Up**, and preview saved text files independently of the working copy. **View commit patch** shows changes against the first parent (or the empty tree for a root commit). Text previews are limited to 128 KiB; binary files and submodule contents are not previewed. No checkout, external diff tool or text conversion is run. Native visual QA remains pending; 77 automated tests pass.


### Comparisons (0.4.2)
Choose **Compare / Working changes** in Git workspace. Compare two branch names or commit IDs using From and To; this is a direct snapshot comparison, not a merge preview. Switch to **Staged changes** (HEAD to index) or **Unstaged changes** (index to working tree) to inspect the current checkout independently of the branch being browsed. Untracked files and submodule changes are excluded. Refresh explicitly reloads results; Cancel stops the read. Patches are plain text and share the existing process timeout/output bounds. No repository mutations occur. All 78 tests pass; native visual QA remains pending.


### Favorite ordering
In **Favorites**, drag a project above or below another to reorder it. The insertion line shows its destination. Up/down icon buttons also move the selected favorite. The order survives restarts, and newly favorited projects append to the end. All Projects retains its normal sorting. Dragging does not auto-scroll; arrow buttons are available for longer moves.


### Workspace layout (0.4.7)
Select a local or remote branch to inspect it directly. A check marker identifies the currently checked-out branch; selection does not switch checkout. The integrated **Changes** tab shows staged/unstaged patches for the current checkout. The inspector now has **Browse files**, **View diff**, and **Compare** actions. The grouped branch list, header, tasks and history layout have been checked in the native Windows app.


### Publish branch notes (0.5.0)
In Git workspace, choose **Publish to repository** under branch notes. Review the exact Markdown and destination, compare the existing copy tab, then explicitly publish. This creates or updates `.companion/branches/<slug>--<hash>.md` only for the checked-out notes branch. Private notes are retained; nothing is staged, committed or pushed. Repository/checkout changes invalidate the preview. Import is available as of 0.7.0; historical publication views remain deferred. Publication state is session-scoped; matching content does not imply it has been committed.

Git workspace refinement (0.7.10): remote branches are grouped under named remotes, with
remote HEAD shown on its target. History shows branch/tag badges, compact graph gutters
and a scrolling end marker. Parent buttons navigate commits. Tasks have progress and a
completed section; drag the divider above Scratchpad or expand it into an owned window.

Markdown scratchpads (0.7.11): use the eye icon to preview Markdown and the code icon to
return to editing, in either the branch pane or expanded window. Preview uses
[Markdig](https://github.com/xoofx/markdig) with native Avalonia rendering. Source and
autosave remain unchanged. Links/images are displayed as text rather than opened or
fetched; large notes remain editable even when they exceed the preview limit.
