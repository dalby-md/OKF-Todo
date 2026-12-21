# Installed Contract Test User Stories

The installed contract test project verifies an installed Windows copy of OKF Todo across both its live desktop window and its external AI harness surfaces. It uses only the Windows-installed executable, installed OKF files, and isolated disposable SQLite databases.

The project is disabled in the main solution by default because these stories require a Windows installation of OKF Todo. They can still be run explicitly whenever the installed product contract needs verification.

## Desktop GUI user stories

### Open the installed desktop window and enforce single-instance startup

As a desktop user launching the installed `Okf-Todo.exe`, I want the visible Photino window to load the WebView2 workspace while blocking duplicate GUI launches against the same database.

The `DesktopSmoke` test verifies that:

- Installed `Okf-Todo.exe` starts a local static file server, opens a visible Photino window, and loads `index.html` in WebView2.
- The disposable SQLite database passed via `--database-path` is initialized.
- A second GUI launch against the same database exits immediately without starting a second server.
- Personal preferences in `%LOCALAPPDATA%\Okf-Todo\app-preferences.json` remain unchanged.

### Walk through daily desktop workflows at full speed or human watch speed

As a developer or reviewer verifying an installed Windows build (`Fast` or `Watch` mode), I want one automated end-to-end GUI run to exercise daily task workflows inside the real installed desktop window, either as fast as possible or at a watchable pace with visual chapter progress.

The opt-in `DesktopShowcase` test verifies 16 chapters against the live installed window:

- First-run sample-data seeding (50 marked tasks), reset confirmation gating, and selective sample-data removal.
- Task list creation, renaming, deletion, and drag-and-drop reordering.
- Task creation across concrete lists and **All lists** using buttons and function-key shortcuts (`F2`, `F8`).
- Metadata fields, optional **Task details** sections (**Source**, **Owner**, **Responsible**, **Relationships**), Select2 tag entry/removal, and `F8` saving.
- TinyMCE HTML editing, inline PNG image paste served over `app://image/<id>`, and the **Unsaved changes** warning dialog.
- TOAST UI Markdown WYSIWYG and CodeMirror source editing.
- Checklist creation, completion progress, reordering, and confirmed deletion, plus file attachment storage with SHA-256 hashing.
- Typed task relationships, cross-list navigation, and the hidden-context disclosure banner.
- Timeline comment creation, confirmed comment deletion, and **All activity** / **Comments** / **Changes** filtering.
- Triage views (**Attention**, **Act now**, **Waiting**, **Ready**) and waiting-target transitions.
- `F3` search focus, **Compact** and **Expanded** filter layouts, filter chips, and sort modes/directions.
- Starred tasks, single-task and bulk selection list moves, and **Undo**.
- Work inventory export presets, recipe sorting, live preview, and **Copy as HTML** / Markdown fallback without leaking bodies or comments.
- `F9` completion, read-only task review, finished-task edit-lock toggling, reopening, and cancellation.
- Reversible **Trash**, toast **Undo**, bulk move of cancelled work to Trash, restoring, permanent deletion, and **Empty Trash**.
- **Dark** color scheme, font sizes, **Stacked** / **Auto** layout, standard badge color reset, offline **Help** (`F1`) with live runtime paths, zero console/page/HTTP errors, and clean window exit.

## MCP user stories

### Create and read a task

As a user working through an AI harness, I want to create a task through the installed MCP server and read it back, so that I know MCP can persist a usable task through its published tool contract.

The test verifies that:

- The installed MCP server advertises `task_create` and `task_get`.
- The installed MCP server advertises list discovery and task-move tools.
- List discovery returns the automatically created **Default list**.
- A task can be created with a title, type, Markdown body, priority, and tags.
- Omitting a list assigns the task to **Default list** through the shared resolution rule.
- The new task starts in the `ACTIVE` state.
- The task can be read back through MCP.
- The task is present in SQLite.
- A `TASK_CREATED` history entry is recorded.

### Update a task without losing existing information

As a user working through an AI harness, I want an MCP update to preserve information that I did not ask to change, so that replacement-style updates do not accidentally remove the task body or tags.

The test verifies that:

- The harness reads the current task before updating it.
- The title can be changed through `task_update`.
- The existing body and tags are preserved in the replacement payload.
- The changed title is stored in SQLite.
- At least one `TASK_UPDATED` history entry is recorded.

## OKF command-adapter user stories

### Create a task with a diagnostic attachment

As a user who has given an AI harness the installed OKF context, I want it to create a task and attach customer diagnostic evidence through the installed command adapter, so that application validation, attachment metadata, and history are preserved.

The test verifies that:

- The installed OKF contract documents `task.create`, `task.attachment.create`, `taskTypeCode`, `taskListId`, the **Default list** fallback, and `base64Data`.
- A customer investigation task can be created with source information and tags.
- A text attachment can be supplied as Base64 content.
- The attachment content and content type are persisted.
- A SHA-256 hash is calculated.
- An `ATTACHMENT_ADDED` history entry is recorded.

### Update a task from the installed OKF contract

As a user who has given an AI harness the installed OKF context, I want it to follow the documented read-first update workflow, so that fields outside the requested change remain intact.

The test verifies that:

- The installed OKF contract documents `task.get`, `task.update`, and the requirement to preserve fields.
- The harness reads the existing task before updating it.
- The title can be changed while the existing body and tags are preserved.
- The changed title is stored in SQLite.
- At least one `TASK_UPDATED` history entry is recorded.

## OKF-guided direct SQLite user stories

### Create a task and attachment from installed OKF table knowledge

As a user who has explicitly granted an AI harness direct database access, I want it to use the installed OKF table descriptions to create a task and attachment, so that it can construct a valid database change without MCP or repository source context.

The test verifies that:

- The installed OKF files describe the required `TaskLists`, `TaskItems`, `TaskAttachments`, `TaskTypes`, and `TaskStatuses` columns.
- The harness resolves the required task-list ID by explicit reference, task context, the list named **Default list**, manual list order, or zero-list creation, in that order.
- Active task-type and task-status identifiers are read from the database rather than guessed.
- SQLite foreign-key enforcement is enabled.
- The task, its required list ownership, and the attachment are inserted in one transaction using parameterized SQL.
- Attachment bytes, file size, content type, SHA-256 hash, description, and UTC timestamp are stored.
- The inserted records can be read directly from SQLite.
- The installed application can also read the directly inserted task.
- Direct insertion does not automatically produce `TASK_CREATED` or `ATTACHMENT_ADDED` history.

### Update a task from installed OKF table knowledge

As a user who has explicitly granted an AI harness direct database access, I want it to update a selected task using the installed OKF table description, so that the harness can make a controlled direct change and verify its limitations.

The test verifies that:

- The installed OKF files describe the required `TaskItems` columns.
- The task is selected by its numeric ID.
- The title and `UpdatedAt` value are changed using parameterized SQL.
- Exactly one task must be affected.
- The updated task can be read through SQLite and the installed application.
- Direct updating does not automatically produce a `TASK_UPDATED` history entry.

## Isolation boundary

All stories run against a new disposable database under the test runner's temporary directory. The tests do not use the normal user database, repository documentation, application project references, publish output, or installer staging as product context.
