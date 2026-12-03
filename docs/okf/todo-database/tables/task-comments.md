---
type: SQLite Table
title: TaskComments
description: Stores human-written comments owned by tasks.
resource: https://github.com/dalby-md/OKF-Todo/blob/main/Okf-Todo/Data/AppDbContext.cs
tags:
  - sqlite
  - todo
generated:
  by: "process:compile-okf-context"
  at: "2026-07-25T00:00:00Z"
---


# TaskComments

## Purpose

Stores human-written comments owned by tasks.

## Schema

| Column | SQLite type | Null | Default | Role |
| --- | --- | --- | --- | --- |
| `Id` | `INTEGER` | No | `-` | primary key position 1 |
| `TaskId` | `INTEGER` | No | `-` | foreign key to TaskItems.Id |
| `CommentText` | `TEXT` | No | `-` | value |
| `CreatedAt` | `TEXT` | No | `-` | value |
| `UpdatedAt` | `TEXT` | Yes | `-` | value |

## Relationships

- `TaskId` references [TaskItems](task-items.md).`Id`; delete `CASCADE`, update `NO ACTION`.

## Indexes

- `IX_TaskComments_TaskId` on `TaskId`: non-unique.

## Integrity Rules

See [Database Integrity Rules](../references/integrity-rules.md) for cross-table policy.

## Application Semantics

Structural facts are generated from the inspected SQLite database. Application behavior is governed by the product data model and services.

## Sources

- [Data model](https://github.com/dalby-md/OKF-Todo/blob/main/docs/DATA_MODEL.md)
- `Okf-Todo/Data/AppDbContext.cs`
