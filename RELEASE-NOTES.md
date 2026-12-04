## 0.7.12 — Compact inline diff gutter

- Enable Monaco compact mode below the existing 700-DIP split threshold, removing the duplicate before-file line-number gutter from inline diffs.
- Keep both numbered editors in wide side-by-side mode. Resizing updates the presentation without replacing document models.

## 0.7.11 — Markdown scratchpad preview

- Add Markdig 1.6.0 with native Avalonia rendering in both sidebar and expanded scratchpads.
- Switch between Markdown source and formatted preview using localized Lucide controls.
- Render headings, emphasis/strikethrough, lists, task checkboxes, quotes, fenced code and pipe tables.
- Preserve original Markdown, task identities and existing notes autosave/publication behavior.
- Keep links/images as text, with no HTML execution, navigation or remote image requests.
- Limit preview to 100,000 characters without truncating editable/saved source. Code remains LTR in Arabic UI.

## 0.7.10 — Git workspace refinement

- Replace boxed remote browsing with flat, expandable local/remote groups; show symbolic remote HEAD on its target branch.
- Constrain the graph gutter to the shared loaded-history lane count, and render the history boundary as the final virtualized list item.
- Decorate commits with Git-resolved local/remote branch, HEAD and commit-tag badges, including annotated tags.
- Show parent counts and navigate parent commits; comparisons retain the first-parent default.
- Add task progress, collapsible completed tasks, a task/scratchpad splitter and a shared-state scratchpad popout with save-failure protection.
- Keep English/Arabic live localization and fixed pane ordering. Ref names, paths and commit IDs stay LTR.
- Compact density, persistent window/pane dimensions and choosing a merge comparison parent remain follow-ups.

## 0.7.9 — Live language switching

- Preview English/Arabic immediately in Settings; Save settings retains the preference.
- Refresh existing window titles, labels, tooltips, dropdowns and localized text direction without rebuilding windows.
- Preserve pane positions, selections, input, notes and code-viewer models.
- Existing recorded messages retain their language; subsequent messages use the current selection.

## 0.7.8 — Localization safeguards and viewer accessibility

- Pass localized source/Before/After accessibility labels into the embedded viewer; retain LTR code/diff geometry.
- Validate viewer labels with per-field English fallbacks for absent or invalid values.
- Check source resources for duplicate/mismatched keys and unresolved literal C#/XAML lookups.
- Include the viewer-label module in incremental build inputs and its tests in the npm test suite.
- Monaco's own internal messages and broader native accessibility/translation review remain outstanding.

## 0.7.7 — RTL layout corrections and expansion checks

- Anchor the Name column heading so RTL text does not crowd Technology.
- Use Lucide icons with localized tooltips/accessibility for compact Git and terminal/Explorer actions.
- Add Debug-only pseudo-localization, preserving format tokens and inserted data while expanding resource text.
- Record native English/Arabic main-library and Settings observations and remaining review scope in docs/LOCALIZATION.md.

## 0.7.6 — Progress and validation localization

- Localize batch-check/Git-refresh progress, cancellation, failure and launch-save feedback.
- Localize App-owned discovery-depth and notes-import validation; reject invalid depth before saving.
- Preserve stored diagnostic warnings and machine-readable values.
- Update AR-0001 with App-message coverage; native translation review and downstream diagnostics remain open.

## 0.7.5 — Git overview and file-browser localization

- Localize overview/file-browser controls, status messages, upstream summaries and change/file-type presentation.
- Preserve paths, object IDs, Git codes and pane positions; use icon-only overview refresh with localized tooltip.
- Fix preview failure handling to track loading state explicitly rather than inspect English text.
- Record remaining localization gaps in AR-0001; Arabic remains a preview.

## 0.7.4 — Comparison and notes dialog localization

- Localize notes publication/import explanations, preview states and action labels.
- Translate comparison mode display labels without changing their internal identifiers.
- Localize Companion's viewer toolbar, fallback labels and status descriptions; preserve source content and Markdown formats.
- Use icon-only preview refresh actions and wrapping action rows, keeping consequential action labels explicit.
- Git overview/file browsing, some technical messages, Monaco's built-in UI and native translation/usability review remain outstanding.

## 0.7.3 — Git workspace and dependency localization

- Localize Git workspace controls, history/branch summaries, note-save feedback and clipboard confirmation.
- Keep workspace panes and graph positions stable; Arabic note inputs use RTL text flow.
- Localize dependency explanations, check statuses, severity/relation labels and health badges in the App layer without changing Core report data.
- Use a Lucide refresh action with localized tooltip and accessible name in the Git workspace.
- Comparison/publication dialogs, embedded-viewer controls, remaining technical messages and native translation/usability review remain outstanding.

## 0.7.2 — Project-window localization

- Localize Components, Manage Project and Logs window controls and titles in English and Arabic.
- Localize project availability/freshness, favorite actions, compact Git summaries, library action messages and picker descriptions.
- Keep raw Git/filter values, paths, branch names and diagnostic content unchanged; Arabic counts use label/count wording.
- Use a Lucide refresh action with localized tooltip and accessible name in Logs.
- Reserve space beside the Settings scrollbar to prevent overlap.
- Arabic remains a preview; remaining Git/dependency surfaces and native translation/usability review are outstanding.

## 0.7.1 — Localization foundation

- English and Arabic `.resx` resources for main-library and Settings labels, tooltips and accessible names.
- Persist System default / English / العربية selection; save and restart to apply.
- Keep pane positions and internal filter/theme values stable; use RTL on localized Arabic text.
- Compact Add Project and Logs toolbar actions with Lucide icons and localized tooltips.
- Arabic is a partial preview: other windows, detailed statuses/errors and Monaco UI are not yet fully localized. Human translation and native RTL usability review remain outstanding.

## 0.7.0 — Import published branch notes

- Explicit local-versus-repository Monaco preview and replacement of branch notes/tasks.
- Revalidate repository notes and checkout before import; reject changed local notes.
- Preserve task IDs and completion state, save before updating the editor, and retain a unique recovery JSON copy outside the repository.
- Import is limited to the checked-out branch's working-tree document; no repository writes, staging or commits.
- Automatic reconciliation, recovery UI and historical imports remain deferred.

## 0.6.1 — Full-file comparisons

- Changed-file picker with read-only side-by-side diffs and automatic inline layout in narrow panels.
- Complete original/modified contents for commits, staged changes and tracked unstaged files.
- Commit View diff opens the comparison directly; root commits compare against an empty tree.
- Full patch toggle, change navigation, syntax highlighting and whitespace changes shown.
- Lazy bounded previews with clear unsupported-file messages and stale-selection cancellation.

## 0.6.0 — Monaco read-only viewer

- Bundled offline Monaco in working changes, comparisons, commit patches and file previews.
- Added/removed line backgrounds, gutter bars, overview markers and previous/next hunk navigation.
- Syntax highlighting for saved file previews; read-only editor with plain-text fallback.
- WebView2 runtime required for the enhanced viewer; no code upload or CDN loading.
- Full-file side-by-side diffs remain future work; patch views retain Git's context and scope.

## 0.5.0 — Publish branch notes

- Explicit Markdown preview and publication into `.companion/branches`.
- Private autosave remains independent; publication never stages, commits or pushes.
- Reject changed previews/checkouts, conflicts, unrelated destinations and reparse-point paths.
- Versioned metadata and stable task IDs preserve note/checklist identity.
- 91 tests pass. Import and durable divergence tracking remain planned.

## 0.4.7 — Complete workspace layout pass

- Compact header, grouped local/remote branches and direct selection-to-inspection.
- Integrated History / Changes tabs, with current-checkout staged and unstaged patches.
- History boundary follows short lists; direct View diff action in the inspector.
- Task entry above task rows, section separators, smaller tabs and softer borders.
- Native Windows history and Changes views inspected; automated suite passes.

## 0.4.6 — Visible running version

- All application window titles show the running assembly version, including the main library and Git workspace.
- Version labels come from build metadata rather than hardcoded UI strings.

## 0.4.5 — Git workspace layout

- Distinct branch/notes surfaces, compact graph rows and labeled primary actions.
- Resizable, collapsible commit inspector and collapsible notes panel.
- Task counts/empty state, friendly timestamps, full-hash copy and accurate history boundaries.
- 83 automated tests; native visual QA remains pending.

## 0.4.4 — Reorderable favorites

- Drag favorites above/below another row, with an insertion indicator.
- Accessible up/down icon buttons as an alternative.
- Saved order survives restarts; newly added favorites append.
- All Projects sorting unchanged. 82 tests pass, including pointer drag and persistence.

## 0.4.3 — Compact branch planning pane

- Tasks now sit above the scratchpad and grow with their contents, scrolling beyond 40% of the pane height.
- Notes immediately follow the task controls and use remaining space.
- Compact Lucide action buttons include tooltips and accessible names.

## 0.4.2 — Comparisons and working-tree diffs

- Compare branch/commit snapshots with explicit From and To revisions.
- Inspect staged and unstaged patches for the current checkout.
- Refresh, cancellation, resolved commit IDs and clear scope labels.
- 78 tests pass, including staged/unstaged separation and unchanged working files.
- Patches remain plain text; native visual QA remains pending.

## 0.4.1 — Read-only commit inspection

- Browse historical commit folders and bounded text previews without checking out files.
- View commit patches against their first parent, including initial commits.
- Binary/large-file handling and explicit submodule labels.
- 77 tests pass; native visual QA remains pending.

## 0.4.0 — Git workspace foundation

- Added local/remote branch browser and read-only inspection.
- Native commit graph with bounded incremental history and commit metadata.
- Autosaved branch scratchpad and editable checklist, stored locally outside repositories.
- Draggable workspace panels; existing Git overview retained for working changes.
- 76 tests pass, including real repository inspection, graph layout, notes persistence and failed-save protection.
- Branch actions, files/diffs, SVG export and native visual QA remain pending.

## 0.3.3

- Added per-project component/dependency checks and Check all projects, with progress and cancellation.
- Saved dependency reports between sessions; show last-checked timestamps and May be stale labels.
- Explicit unsupported dependency coverage for non-NuGet projects.

# VSCodeCompanion 0.3.2 preview

Replaces Components and Manage project expanders with compact text/button rows.
Components opens a selectable path list; Manage project opens an editor for the
specific project, independent of main-window selection. Windows are reused per
project. Validation: 70 tests pass, including editing/removing the original entry
after selecting another project. Build has zero warnings/errors.

Compacts project details: aligned Git action buttons, nonzero change counts,
conditional error rows, collapsed Components/Manage project sections, inline
dependency Review and a launch-settings gear. Default-size .NET details fit without
scrolling while the collapsed sections remain closed. 69 tests pass.

Adds a read-only Git overview with change counts, changed files, local upstream
ahead/behind counts, latest commit and 30-entry history. Manual checks allow 30
seconds per command and retain cancellation/output limits. Branch creation,
scratchpads/todos, tree browsing and merge assistance are recorded as future scope.
Validation: 69 tests pass, including real divergent local branches and staged/
unstaged overlap; build has zero warnings/errors.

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
