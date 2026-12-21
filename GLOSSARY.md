# Glossary

## Installed Contract Test

An automated black-box test whose product inputs are limited to files placed by the Windows installer. For OKF Todo, it uses the installed OKF bundle, the installed executable's OKF command and MCP modes, and temporary SQLite databases created through those modes.

## Installation Root

The directory containing the installed OKF Todo application. Installed contract tests read it from `OKF_TODO_INSTALL_DIR` or default to `%LOCALAPPDATA%\Programs\Okf-Todo`.

## Test Database

A disposable SQLite database created in a test-owned temporary directory by the installed MCP server. It is never the user's normal OKF Todo database.

## Product Context Boundary

The complete product information available to an installed contract test: installed OKF files, OKF command responses, MCP protocol responses, and observable SQLite state. Repository documentation, source code, application assemblies used as libraries, and internal services are outside this boundary.

## OKF/SQLite Test Path

The supported installed-contract path that reads the installed OKF guidance and invokes `Okf-Todo.exe --okf-command --okf-database-path` against a temporary SQLite database. Mutations use the application adapter so validation and history are preserved.

## OKF-Guided Direct SQLite Capability Test

A deliberately separate test that validates installed OKF table descriptions and then constructs raw SQLite inserts or updates against a disposable database. It proves structural capability while also proving that direct writes bypass application validation and automatic history.

## App Shell

The Photino.NET desktop window hosting the static web UI.

## TaskItem

The tracked work item in OKF Todo (`TaskItem` in C# and `TaskItems` in SQLite). Each task belongs to one `TaskList`, carries a title, required `TaskType`, `TaskStatus`, optional `TaskPriority`, `TaskSource`, `Body`, tags, checklist items, attachments, typed relationships, comments, waiting state, and automatic `Timeline` history.

## TaskList

A named container that owns a set of tasks (`TaskList` in C# and `TaskLists` in SQLite). Every installation seeds at least one default list, and views can filter to one list or show **All lists**.

## Body and BodyFormat

The rich description stored on a `TaskItem`. `Body` holds sanitized HTML when `BodyFormat` is `HTML` (edited with TinyMCE) or Markdown text when `BodyFormat` is `MARKDOWN` (edited with TOAST UI Editor in Markdown or WYSIWYG mode).

## Lookup

A controlled vocabulary entry with a stable `Code` used in application logic, CLI commands, and MCP tools, plus a configurable display `Name`, sort order, active flag, and optional default flag. Controlled lookups cover task types, statuses, priorities, sources, body formats, relationship types, and log event types.

## TaskWaitingFor

A waiting episode recorded for a task (`TaskWaitingFor` in C# and `TaskWaitingFors` in SQLite). At most one unresolved waiting record (`ResolvedAt IS NULL`) exists per task, placing an active task in the **Waiting** view and excluding it from **Ready** and **Act now** until cleared or resolved.

## Timeline

The chronological history of a task combining user-authored comments (`TaskComments`) and automatic audit entries (`TaskLogEntries`) recorded when fields, status, waiting state, checklist items, relationships, attachments, list membership, or Trash state change.

## Trash

Soft-deleted state (`DeletedAt IS NOT NULL`). Trashed tasks leave normal views and relationship options until restored or permanently deleted.

## Sample Data

Optional demonstration tasks seeded with `IsSampleData = 1` so the user can explore views, checklists, waiting states, and relationships and later remove the sample records without touching their own tasks.

## Image Reference

A stable reference (`app://image/<id>`) to an inline body image stored in SQLite (`Images`).

Example:

```html
<img src="app://image/42">
```

## Image Resolver

The frontend and bridge logic that turns an `app://image/<id>` reference into renderable image bytes for the HTML or Markdown editor and read-only viewer.

## Image Import

Adding an inline body image from paste, drag and drop, or the editor file picker, storing the image bytes in SQLite through `image.create`.

## Message Bridge

The Photino JavaScript-to-C# communication channel. Desktop UI operations send JSON request and response envelopes over this bridge rather than calling an HTTP server.

## Message Envelope

The JSON shape used on the Photino message bridge. Requests include `messageId`, `type`, and `payload`; responses include the same `messageId`, a result type, `ok`, and either `payload` or `error`.

## Offline-First

OKF Todo creates, edits, searches, backs up, and restores tasks locally in SQLite without network access, accounts, or hosted services.

## Sanitizer Allowlist

The explicit set of HTML elements, attributes, and URL schemes accepted before storing or rendering task HTML and rendered Markdown.

## Static UI

HTML, CSS, JavaScript, jQuery, TinyMCE, and TOAST UI assets stored under `Okf-Todo/wwwroot`, without npm, Vite, Vue, React, or a bundler.

## Static Asset Loader

The local loopback static file server started by Photino to serve packaged HTML, CSS, JavaScript, Help guides, and editor assets to the desktop WebView.
