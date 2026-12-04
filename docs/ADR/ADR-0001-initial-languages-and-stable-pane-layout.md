# ADR-0001: Initial languages and stable pane layout

Status: Accepted  
Date: 2026-12-03  
Decision participants: Project owner (explicit direction in conversation)  
Related design: [Global button and localization policy](../../DESIGN.md#global-button-and-localization-policy)  
Supersedes / superseded by: None

## Context

Localization needs an early RTL target while preserving the spatial familiarity of the
project library and Git workspace. Compact actions should avoid unnecessary translated
button labels without sacrificing discoverability or accessibility.

## Options considered

- English only initially: simplest, but delays finding RTL and mixed-direction problems.
- English and Arabic with whole-window mirroring: changes the positions of established panes.
- English and Arabic with stable panes and localized text direction: preserves layout,
  while requiring deliberate direction handling inside controls.

## Decision

Start with English (LTR), then Arabic (RTL). Keep the established positions of major panes,
navigation and splitters wherever possible. Apply Arabic text direction locally; do not
mirror the whole application shell. Any necessary exception needs an explicit design revisit.

Prefer established Lucide icons with localized tooltips and accessible names over action
button labels. Lucide remains the sole application icon provider. Retain explanatory text
and labels where an icon alone would be ambiguous or obscure a consequential action.

## Consequences

Test bidirectional text boundaries, Arabic shaping/font fallback, truncation, count
messages, selection/caret behavior, keyboard access and screen-reader order early.
Paths, hashes, code/diffs and Git graph geometry retain their appropriate LTR presentation.
Do not translate user content or mirror all icons indiscriminately. Tooltips and accessible
names still require translations; icon-first is a space-saving policy, not an i18n shortcut.

## Validation and delivery

Implementation began in 0.7.1 with partial main-window and Settings coverage. The design uses `.resx` resources, English fallback and
an initial restart-based language preference. Validate matching pane positions in English
and Arabic, representative mixed text and technical values, accessible icon actions,
count messages and packaged resources. Translation review is required before claiming
Arabic support complete. The initial headless checks verify stable pane geometry; native
usability and broader translation coverage remain outstanding.

## History

- 2026-12-03: Accepted from the project owner's language, layout and icon policy direction.

## Amendment: live switching (0.7.9)

The initial restart requirement is superseded. Language changes preview immediately;
Save settings retains the preference. Existing windows and editing context are preserved.
