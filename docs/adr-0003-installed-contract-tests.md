# ADR 0003: Installed MCP and OKF Contract Tests

## Status

Accepted and implemented in `Okf-Todo.InstalledContractTests` (including `Adr0003CrossLayerAndParityCases`, `InstalledDesktopSmokeCases` for installed Photino desktop window/mutex verification, and opt-in `InstalledDesktopShowcaseCases`).

## Context

OKF Todo ships an OKF context bundle and one executable whose startup modes provide the desktop application, application command adapter, and MCP server. Automated acceptance tests must prove that an AI harness can understand the installed context, use both supported command paths, and observe the resulting SQLite data without relying on source-code knowledge.

Tests that reference application projects, EF Core entities, internal services, repository documentation, publish output, or a developer database would not verify the installed user experience. Browser automation is also the wrong boundary because these contracts are exposed through files, MCP over standard input/output, and SQLite rather than through the desktop UI.

## Decision

Add a separate Windows installed-contract test project. The test project is a test runner and is not part of the installed product. Its complete product input is limited to files produced by the Windows installer:

- `{install}\okf\todo-database\index.md` and the installed files reachable from it.
- `{install}\Okf-Todo.exe`, invoked either with `--okf-command` and `--okf-database-path` as directed by the installed OKF application-command reference, or with `--mcp` and `--database-path` for MCP stdio.
- Fresh temporary SQLite databases created separately through the installed OKF command adapter and the installed MCP server.
- For desktop tests, the executable version and the public `OkfTodo.DesktopTestIsolation` assembly metadata in the matching installed DLL. Version `1` requires support for separate database and preferences paths, per-database instance locks and backup destinations from those isolated preferences. Read the marker without loading product code. Reject unmarked builds before launch.

The tests must not reference `Okf-Todo` or another application project. They must not read the repository's `docs\okf` directory, installer staging directory, publish output, application database, or user preferences.

The installed executable's OKF command and MCP modes are hard preconditions. A missing `{install}\Okf-Todo.exe` fails environment validation and does not skip tests.

Use xUnit, the official .NET MCP client, and `Microsoft.Data.Sqlite` for the headless contract tests. Only the desktop checks use WebView2 automation. The suite runs offline without an AI model or external service.

Each test receives an isolated temporary directory and database. It launches and terminates only the installed processes required for that test, uses bounded timeouts, and removes temporary data after completion. Desktop tests check launch arguments, the WebView2 profile and backup destinations before starting a process. They verify the private database and settings at startup and cleanup. The runner must never reserve the personal instance lock, watch the personal data directory, open personal files or restore earlier copies. The user can keep working during a test.

Implement every core business case through both supported installed paths:

- **MCP path:** invoke the relevant MCP tools through `{install}\Okf-Todo.exe --mcp --database-path <temporary-database>`.
- **OKF/SQLite path:** follow the installed OKF command-interface contract and send command envelopes to `{install}\Okf-Todo.exe --okf-command --okf-database-path <temporary-database>`.

Also implement a separate **OKF-guided direct SQLite capability path**. It reads and validates the installed OKF table descriptions before constructing inserts or updates against a disposable database. This path proves that a harness with OKF and database access can create or change a task and insert an attachment BLOB. It must explicitly assert that raw writes bypass application validation and automatic history; it is not treated as equivalent to the supported command paths.

The supported OKF/SQLite path must not mutate tables using raw SQL. The installed OKF contract directs normal mutations through the application command adapter so validation, lifecycle timestamps, and automatic history are preserved. Direct SQLite mutation is limited to the clearly named capability tests and disposable databases. Other direct SQLite access in the tests is read-only evidence and schema inspection.

The initial suite covers:

1. Installation contract: the required installed executable and OKF entry point exist.
2. OKF structure: the installed entry point and its internal links are valid and remain inside the installed OKF root.
3. MCP protocol: initialize, list tools, call tools, handle errors, and shut down cleanly.
4. MCP business workflows: add, read, list, and change a task, then read its timeline.
5. OKF/SQLite business workflows: perform equivalent add, read, list, change, and timeline operations through the installed OKF command adapter.
6. Cross-path parity: both paths preserve unchanged values, reject invalid input, report missing tasks, and persist data across process restarts.
7. OKF-guided SQLite capability: insert a task and attachment and update a task directly from installed table knowledge, then prove the application observes the stored values and that automatic history was bypassed.
8. SQLite evidence: direct read-only queries confirm that each installed command path wrote the expected isolated data and history.
9. Cross-layer contract: the schema described by installed OKF agrees with the SQLite schemas created through both installed command paths for documented tables, columns, keys, foreign keys, and indexes.

The installation root is supplied through `OKF_TODO_INSTALL_DIR`. When it is absent, the runner uses `%LOCALAPPDATA%\Programs\Okf-Todo`. The resolved absolute path is printed in test diagnostics.

## Consequences

- The tests exercise the same installed executable modes available to a user and harness.
- Internal refactoring cannot make the tests pass unless the installed external contracts still work.
- The Windows installer must be built and installed before running the suite.
- Because MCP is part of the core executable, every supported installation exposes the same command surface.
- The tests run only on Windows and require no administrator rights, network access, AI credentials, or existing OKF Todo data.
- Desktop checks share the isolation code with the built-code tests. They exercise the installed application through its public interface.
