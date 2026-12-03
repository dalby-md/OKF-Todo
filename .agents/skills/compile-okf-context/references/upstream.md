# Upstream OKF Reference

The bundle targets OKF v0.3. Use the upstream OKF material at this immutable revision:

- Repository: `https://github.com/open-knowledge-format/open-knowledge-format`
- Specification: `https://github.com/open-knowledge-format/open-knowledge-format/blob/527e81aff55992be21507e97004286789126f88c/SPEC.md`
- Reference bundles: `https://github.com/open-knowledge-format/open-knowledge-format/tree/527e81aff55992be21507e97004286789126f88c/bundles`
- Stack Overflow root index: `https://github.com/open-knowledge-format/open-knowledge-format/blob/527e81aff55992be21507e97004286789126f88c/bundles/stackoverflow/index.md`
- Stack Overflow table index: `https://github.com/open-knowledge-format/open-knowledge-format/blob/527e81aff55992be21507e97004286789126f88c/bundles/stackoverflow/tables/index.md`
- Representative table concept: `https://github.com/open-knowledge-format/open-knowledge-format/blob/527e81aff55992be21507e97004286789126f88c/bundles/stackoverflow/tables/badges.md`
- Revision: `527e81aff55992be21507e97004286789126f88c`

OKF development moved here from `GoogleCloudPlatform/knowledge-catalog` (v0.1) and `GoogleCloudPlatform/open-knowledge-format` (v0.2); both are deprecated.

The local `references/okf/SPEC.md` is an unmodified copy of the v0.3 specification at that revision, retained as an offline fallback. It is published under the Apache License 2.0 by its authors. Upstream examples are intentionally not vendored.

The validator requires `type`, `title`, `description`, and `generated` (with `by` and `at`) on every concept, and `okf_version: "0.3"` in the bundle-root `index.md`. `type` is the only key the specification itself requires; the others are this bundle's house rules.
