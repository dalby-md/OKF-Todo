---
type: Database Integrity Rules
title: Database Integrity Rules
description: Summarizes database-enforced and service-level integrity rules.
resource: https://github.com/dalby-md/OKF-Todo/blob/main/docs/DATA_MODEL.md
tags:
  - sqlite
  - todo
generated:
  by: "process:compile-okf-context"
  at: "2026-12-21T00:00:00Z"
---

# Database Integrity Rules

- Every application connection enables SQLite foreign-key enforcement, and writable file connections enable WAL journaling and a 5-second busy timeout.
- Required relationships use non-null foreign keys.
- Task-owned rows cascade when the owning task is deleted.
- Lookup and retained-history references use restricted deletion where configured.
- Lookup `Code` values are unique per lookup table, and `AppDbContext` normalizes lookup saves so at most one row per lookup table has `IsSelected = 1`.
- Every task has one required `TaskListId`; deleting a referenced list is restricted until application services move its tasks.
- `TaskLists.Name` is unique with SQLite `NOCASE` collation.
- Tag `Value` is unique with SQLite `NOCASE` collation.
- `TaskTaskTags` uses `(TaskId, TaskTagId)` as its composite key.
- `TaskWaitingFors` has a filtered unique index allowing at most one unresolved row per task.
- `Images` requires exactly one owner: an issue or a task.
- `TaskRelations` prohibits a task from relating to itself.

Lifecycle transitions and append-oriented history behavior are service-level rules; they are not fully expressible as SQLite constraints.
