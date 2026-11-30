# Domain docs

This repository uses a single-context layout:

- `GLOSSARY.md` at the repository root.
- Architecture decision records in `docs/`, named `adr-NNNN-<topic>.md`.

Before exploring the codebase, read the glossary and any ADRs relevant
to the work. If they do not exist, proceed silently. Create them through
domain modeling when terms or decisions are resolved.

Use the glossary's vocabulary in issues, proposals, code, and tests.
Surface conflicts with existing ADRs explicitly.

## The `domain-modeling` skill

The `domain-modeling` skill names its files `CONTEXT.md`,
`CONTEXT-MAP.md` and `docs/adr/`. This repository's names win:

- Where the skill says `CONTEXT.md`, read and update `GLOSSARY.md`.
  Never create `CONTEXT.md` or `CONTEXT-MAP.md`.
- Write new ADRs in `docs/` as `adr-NNNN-<topic>.md`, numbered after
  the highest existing one. Never create `docs/adr/`.
- Keep the glossary's existing format: one `## Term` heading per term,
  followed by its definition. Use the skill's format rules (tight
  definitions, project-specific terms only), not its layout.

Product behavior remains governed by `docs/PRD.md`,
`docs/DATA_MODEL.md`, and `docs/IMPLEMENTATION_PLAN.md`.
