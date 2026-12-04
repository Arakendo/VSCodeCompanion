# Project documentation

[DESIGN.md](../DESIGN.md) remains the source of truth for product scope and the evolving
design. This folder gives decisions and reviews a durable home as the project grows.

| Location | Purpose |
|---|---|
| [Design](../DESIGN.md) | Current design, planned capabilities and explicit non-goals |
| [ADR](ADR/README.md) | Architecture Decision Records: why a significant choice was made |
| [AR](AR/README.md) | Architecture Reviews: evaluate a proposal or implementation and track findings |
| [Release notes](../RELEASE-NOTES.md) | Delivered changes |
| [Localization checks](LOCALIZATION.md) | Development pseudo-language and native review coverage |

## Working conventions

- Keep exploratory ideas and future scope clearly separate from accepted decisions and
  implemented behavior. A new document does not authorize implementation or expand scope.
- Create an ADR for a consequential choice with alternatives and lasting consequences,
  rather than every routine code or UI adjustment. Start proposed; record acceptance only
  when the decision is explicitly made, with a date and rationale.
- Use an AR to examine a bounded proposal or implementation. State the reviewed revision,
  evidence, unresolved questions and follow-up actions. A review is not an ADR or proof
  that its recommendations have been implemented.
- Link decisions and reviews to relevant design sections, code, tests and each other.
  When an accepted decision changes the design, reconcile DESIGN.md in the same change.
  Surface contradictions rather than silently treating the newest file as authoritative.
- Number ADRs and ARs independently using four digits and descriptive lowercase filenames:
  `ADR-0001-short-title.md` and `AR-0001-short-title.md`. Do not reuse published numbers.
- Preserve decision history: supersede an accepted ADR with a new record and reciprocal
  links. Update review findings with dated evidence when they are resolved.
- Keep examples and templates unnumbered. Do not retroactively mark old ideas accepted
  without checking their actual status.

## Guidelines to define next

Future guidelines should cover dependency boundaries, UI/accessibility/localization,
process and provider interactions, persistence/migrations, testing and release practices.
Extract established decisions first, then identify gaps for discussion. This structure
does not introduce a mandatory review board, a new approval gate for routine work or
additional infrastructure.

DESIGN.md stays at the repository root for now to preserve existing references. Larger
topic documents can move here incrementally with links from the design when useful.
