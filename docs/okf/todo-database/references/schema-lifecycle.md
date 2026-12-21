---
type: Database Schema Lifecycle
title: Database Schema Lifecycle
description: Explains startup migrations, staged restore and reset, and CLI database-path overrides.
resource: https://github.com/dalby-md/OKF-Todo/blob/main/Okf-Todo/Program.cs
tags:
  - sqlite
  - todo
generated:
  by: "process:compile-okf-context"
  at: "2026-12-21T00:00:00Z"
---

# Database Schema Lifecycle

At startup, the application first applies any validated restore or reset operation prepared during the previous session. It then calls EF Core `Database.Migrate()` before seeding or normal data access. EF Core creates a missing database and applies every migration not recorded in `__EFMigrationsHistory`.

Restore and reset never overwrite an open database. They validate and migrate a private staging database, create a dated safety backup, record a pending operation, and require the desktop application to close. The next startup atomically installs the staged file as the managed `okf-todo.db` before opening EF Core connections.

Normal desktop and MCP startup use the personal database resolved by `DatabasePathProvider`, or an explicit absolute file passed via `--database-path`. The [Task Application Command Interface](application-command-interface.md) accepts an absolute database file through `--okf-database-path`. Every startup mode runs the same staged-operation check, `Database.Migrate()`, lookup seeding, and `Default list` recovery sequence before accessing task data.

`InitialCreate` is the earliest supported database version. Every future physical schema change must include a reviewed migration. Builds and normal startup must not delete the database automatically.

EF Core mappings, the model snapshot, and committed migrations define intended structure. A live database may lag until startup applies pending migrations and remains evidence of deployed state, not the authority for intended state.
