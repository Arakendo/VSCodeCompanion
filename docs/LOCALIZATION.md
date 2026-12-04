# Localization development checks

English is the fallback; Arabic is a preview. Resource files live under
`src/VSCodeCompanion.App/Localization`. Keep technical values and user documents out of
translation resources. Use formatted messages rather than translating their arguments.

## Text expansion

Debug builds support a session-only pseudo-language. Close any running instance first:

```powershell
$env:VSCODECOMPANION_PSEUDOLOCALIZE = '1'
try {
    dotnet run --project src/VSCodeCompanion.App
} finally {
    Remove-Item Env:VSCODECOMPANION_PSEUDOLOCALIZE
}
```

The override accents and brackets English resource templates and adds about 35% letter
padding. Format tokens and inserted paths/names are preserved. It is not a shipped
language, does not change the saved language preference and is ignored in Release builds.
It stresses expansion only; Arabic direction/shaping needs separate review. Avoid using
this session for normal work, because displayed status messages can appear in local logs.

Check the minimum window sizes, scrollbar gutters, button targets, tooltips, keyboard
focus, screen-reader labels and dialogs with long explanations. A resource-key/placeholder
test and a minimum-width pseudo-locale headless test supplement visual inspection; they
do not prove that every control is unclipped.

## Native review status

On 2026-12-03, native 0.7.6 main-library and Settings screens were inspected in English
and Arabic at the default window size. Pane positions stayed stable, Arabic text rendered,
paths stayed LTR, and Settings fields cleared the scrollbar. The review found crowded
Name/Technology headings and clipped compact actions in Arabic. 0.7.7 anchors the Name
heading and converts compact Git overview/refresh/cancel and terminal/Explorer actions to
Lucide icons with localized accessible names and tooltips. Headless geometry checks cover
the heading correction; a native pass of the updated controls and remaining dialogs is
still required. The review restored the original English preference and closed the app.

Human linguistic review, broader native keyboard/screen-reader testing, Monaco's built-in
UI and general plural-aware formatting remain open in [AR-0001](AR/AR-0001-localization-coverage.md).

## Resource and viewer checks

The .NET suite checks duplicate source keys, matching English/Arabic key sets, format
placeholder parity and literal `Loc.Get`/`Loc.Format`/XAML resource references. Dynamic
key selection is not fully statically analyzed; retain view-model tests for those cases.
Run from a repository checkout so the source-resource test can locate the solution root.

`npm test --prefix web/monaco` checks host-supplied viewer accessibility labels and their
fallbacks alongside patch parsing. The host supplies localized source/Before/After labels
through serialized JSON; the viewer uses them only as accessibility text/options, never
HTML. It keeps document direction LTR and applies the UI language to the document language
attribute. This does not translate Monaco's internal commands/messages or constitute a
native screen-reader certification.

## Live language changes (0.7.9)

Settings previews language immediately; Save settings persists it. Use `l:Text` for
reactive resource bindings and bind localized text direction to `Loc.Source.Direction`.
Localized view models refresh computed display properties without replacing model data.
Translated converters also observe `Loc.Source.Revision`. Keep fixed pane layout and
technical fields LTR. Do not refresh task models on culture changes: their notifications
are edit signals used by autosave. Historical status/error strings are not retranslated.
The headless live-switch regression checks existing windows, titles, directions,
selection/input preservation and absence of task edit notifications in both directions.
