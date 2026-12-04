# AR-0001: Localization coverage after the initial extraction

Status: Complete; follow-up findings remain open  
Date: 2026-12-03  
Reviewer: Coding agent  
Reviewed baseline: Working changes for 0.7.5, not a committed revision  
Related decision: [ADR-0001](../ADR/ADR-0001-initial-languages-and-stable-pane-layout.md)

## Scope and evidence

Reviewed App XAML text-bearing attributes, presentation models and English/Arabic resources.
A literal-attribute scan of Views/*.axaml found only VSCodeCompanion and the `!` indicator.
Bindings, generated strings, JavaScript, Core/Infrastructure diagnostics and native dialogs
are outside that scan's completeness claim. Existing headless tests exercise resource
fallback, placeholders, stable pane geometry and preservation of notes/repository data.
This is a code and automated-test review, not a native visual or linguistic review.

## Findings

| ID | Finding | Priority | Follow-up | State |
|---|---|---|---|---|
| F-01 | Generated App progress and validation text required extraction | High | Batch checks, Git refresh, launch feedback, depth and import validation extracted in 0.7.6; downstream/provider errors remain under F-04 | Resolved for reviewed App messages |
| F-02 | Arabic translations have no human linguistic review | High | Review terminology, mixed direction, shaping, clipping and input behavior in the native app | Open |
| F-03 | Monaco built-in commands/messages remain separate from the translated host controls | Medium | Evaluate bundled language support and distinguish vendor UI from host coverage | Open |
| F-04 | Provider diagnostics and stored report warnings remain original text | Medium | Define structured error/status presentation rather than matching translated strings | Open |
| F-05 | Expansion and plural-format validation | Medium | Debug pseudo-locale added in 0.7.7; general plural formatting and broader visual expansion review remain | Partially resolved |
| F-06 | File-preview failure handling depended on an English Loading prefix | High | Use explicit loading state and regression-test Arabic failure/retry | Resolved in working changes |

## Recommendation

Keep Arabic labeled preview. Review downstream error presentation, then perform
native RTL/accessibility and translation review. Maintain stable panes and technical data.
Do not equate a clean literal-string scan with a fully localized application.

## Follow-up

2026-12-03, 0.7.6 working changes: App-generated batch/Git progress, launch-save failure
feedback, discovery-depth validation and local import validation now use resources.
Regression checks confirm Arabic messages, unchanged settings after failed validation,
and preservation of stored report diagnostics. Native and linguistic reviews remain open.

2026-12-03, 0.7.7: Native main-library/Settings inspection found crowded Arabic column
headings and clipped compact actions; corrected with anchored headings and icon controls.
English preference restored and app closed. Added Debug pseudo-localization with preserved
format tokens/arguments and minimum-width headless coverage. See
[localization checks](../LOCALIZATION.md) for exact coverage and remaining native review.

2026-12-03, 0.7.8: Added source-resource key integrity and literal-reference checks.
Host-owned embedded-viewer accessibility labels now come from the shared resources, with
tested field-level fallbacks. F-03 remains open for Monaco's own internal localization;
the new JavaScript tests validate the label contract, not native assistive-technology use.
