---
type: SQLite Table
title: Issues
description: Stores the legacy rich-text issue records.
resource: https://github.com/dalby-md/OKF-Todo/blob/main/Okf-Todo/Data/AppDbContext.cs
tags:
  - sqlite
  - todo
generated:
  by: "process:compile-okf-context"
  at: "2026-12-21T00:00:00Z"
---


# Issues

## Purpose

Stores the legacy rich-text issue records.

## Schema

| Column | SQLite type | Null | Default | Role |
| --- | --- | --- | --- | --- |
| `Id` | `INTEGER` | No | `-` | primary key position 1 |
| `Title` | `TEXT` | No | `-` | value |
| `Status` | `TEXT` | No | `-` | value |
| `Priority` | `INTEGER` | No | `-` | value |
| `DueUtc` | `TEXT` | Yes | `-` | value |
| `CreatedUtc` | `TEXT` | No | `-` | value |
| `ModifiedUtc` | `TEXT` | No | `-` | value |
| `BodyHtml` | `TEXT` | No | `-` | value |
| `BodyMarkdown` | `TEXT` | No | `-` | value |
| `EditorMode` | `TEXT` | No | `-` | value |

## Relationships

No foreign keys originate from this table.

## Indexes

No secondary indexes are defined.

## Integrity Rules

See [Database Integrity Rules](../references/integrity-rules.md) for cross-table policy.

## Application Semantics

Structural facts are generated from the inspected SQLite database. Application behavior is governed by the product data model and services.
- Unused legacy v1 prototype table retained for `InitialCreate` migration and `CK_Images_OneOwner` compatibility. Application workflows and AI harnesses must read and write [TaskItems](task-items.md) instead.

## Sources

- [Data model](https://github.com/dalby-md/OKF-Todo/blob/main/docs/DATA_MODEL.md)
- `Okf-Todo/Data/AppDbContext.cs`
