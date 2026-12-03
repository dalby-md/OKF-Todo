---
type: SQLite Table
title: TaskRelationTypes
description: Defines forward and reverse labels for task relationships.
resource: https://github.com/dalby-md/OKF-Todo/blob/main/Okf-Todo/Data/AppDbContext.cs
tags:
  - sqlite
  - todo
generated:
  by: "process:compile-okf-context"
  at: "2026-07-25T00:00:00Z"
---


# TaskRelationTypes

## Purpose

Defines forward and reverse labels for task relationships.

## Schema

| Column | SQLite type | Null | Default | Role |
| --- | --- | --- | --- | --- |
| `Id` | `INTEGER` | No | `-` | primary key position 1 |
| `ReverseName` | `TEXT` | No | `-` | value |
| `Code` | `TEXT` | No | `-` | value |
| `Name` | `TEXT` | No | `-` | value |
| `Description` | `TEXT` | Yes | `-` | value |
| `BackgroundColor` | `TEXT` | Yes | `-` | value |
| `ForegroundColor` | `TEXT` | Yes | `-` | value |
| `IsSelected` | `INTEGER` | No | `0` | value |
| `SortOrder` | `INTEGER` | No | `-` | value |
| `IsActive` | `INTEGER` | No | `-` | value |
| `IsSystem` | `INTEGER` | No | `-` | value |
| `CreatedAt` | `TEXT` | No | `-` | value |
| `UpdatedAt` | `TEXT` | No | `-` | value |

## Relationships

No foreign keys originate from this table.

## Indexes

- `IX_TaskRelationTypes_Code` on `Code`: unique.

## Integrity Rules

See [Database Integrity Rules](../references/integrity-rules.md) for cross-table policy.

## Application Semantics

Structural facts are generated from the inspected SQLite database. Application behavior is governed by the product data model and services.

## Sources

- [Data model](https://github.com/dalby-md/OKF-Todo/blob/main/docs/DATA_MODEL.md)
- `Okf-Todo/Data/AppDbContext.cs`
