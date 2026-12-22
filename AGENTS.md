# AGENTS.md Instructions

Respond to the user in English by default.

## Project & Product Source Of Truth

OKF Todo is a personal local-first desktop developer/support task system built on modern .NET / C#, Photino, SQLite, EF Core, and a static HTML/CSS/JavaScript UI.

Read these authoritative specs before implementing product changes:

```text
/docs/PRD.md
/docs/DATA_MODEL.md
/docs/IMPLEMENTATION_PLAN.md
```

Keep `AGENTS.md` focused on stable repository operating constraints rather than duplicating detailed product requirements.

## Help Audience & Synchronization — Hard Rule

`docs/help/using-okf-todo.md`, `docs/help/okf-layer.md`, and `docs/help/mcp-server.md` are end-user guides and the single canonical source for in-app offline Help:

- **`using-okf-todo.md`:** write from the desktop user's perspective in workflow order using exact current UI labels. Every change to user-visible desktop behavior (creation, saving, fields, editors, lists, views, search, filters, sorting, selection, lifecycle, Trash, preferences, backups, attachments, relationships, comments, Timeline, labels, shortcuts, or navigation) must update `using-okf-todo.md` in the same change.
- **`okf-layer.md` and `mcp-server.md`:** write for end users connecting Codex, Claude Code, or another assistant to turn emails, transcripts, notes, and logs into reviewed artifacts. Lead with outcomes, prompt examples, the **draft-review-save-verify** approval workflow, privacy boundaries, and current capabilities. Explain OKF as context and MCP as the optional local action bridge (neither is an AI model, email connector, or autonomous service). Keep schemas, JSON envelopes, and CLI details in advanced-reference sections—except put the concrete installed and source-checkout `index.md` paths at the top of `okf-layer.md`.
- **In-app output parity:** never maintain a separate edited Help copy under `wwwroot`. After changing any file under `docs/help/`, rebuild `Okf-Todo` and verify that the normal output under `wwwroot/help` matches the canonical source byte-for-byte.

## Stack, Coding Style & Frontend

- Target Windows PowerShell or `cmd` in command examples.
- Use dependency injection and `ILogger` abstractions; never use `Console.WriteLine` in application code.
- Keep business rules in services, not UI event handlers. Prefer readable, boring code over clever abstractions.
- Use `TaskItem` as the C# entity name (avoiding `System.Threading.Tasks.Task`).
- Use stable lookup `Code` values in application logic and lookup `Name` values only for display.
- Keep the UI static under `Okf-Todo/wwwroot` (no npm, Vite, Vue, React, or bundler unless explicitly requested): `js/jquery.min.js`, `js/app.js`, `js/editor.js`, `css/app.css`, and `css/dark-theme.css`.
- Preserve the Photino startup sequence (`PhotinoServer.CreateStaticFileServer` → `/index.html` readiness probe → `PhotinoWindow.Load(".../index.html?v=<timestamp>")` + `app://` custom scheme handler). Use the `photino-diagnostics` skill for blank-window or startup troubleshooting.

## Database Migrations & OKF Context

- Apply pending EF Core migrations at startup via `Database.Migrate()` before seeding or data access; never call `EnsureCreated()` in application startup. `InitialCreate` is the earliest supported database version.
- Every physical schema or database-design change (entities, mappings, tables, columns, keys, FKs, indexes, constraints, delete behavior, lookup schema, or initialization rules) must include a reviewed EF Core migration and a regenerated, validated OKF bundle under `docs/okf/todo-database` using the repo-local `compile-okf-context` skill in the same change.

## Installation Data Safety — Hard Rule

- Installation, upgrade, repair, and uninstallation must never overwrite, replace, bundle, move, or delete `%LOCALAPPDATA%\Okf-Todo\okf-todo.db` or any custom user database.
- Every installer and package build must fail (`packaging/packaging-safety.ps1`) if its staged payload contains a SQLite database or if installer logic targets the managed user database path.
- Database replacement is allowed only through the app's explicit validated restore and confirmed reset workflows (with dated safety backups).

## Microsoft Store, Inno Setup & Release Artwork — Hard Rule

- Use `Okf-Todo/Resources/Okf-Todo-icon.png` as the source icon across the desktop app, Microsoft Store/MSIX package, and Inno Setup installer, keeping `Okf-Todo/wwwroot/favicon.ico` synchronized with it.
- Use `docs/images/okf-todo-task-workspace.png` for the Microsoft Store listing and regenerate it before every release with `docs/images/screenshots/capture.ps1`.

## MCP Feature Parity — Hard Rule

Treat MCP as a broad secondary or primary interface to OKF Todo. Every new or changed capability requires an explicit MCP applicability decision in the same change:

- Expose headless-applicable domain capabilities through MCP using the shared service and validation layer, accurate read-only/destructive/idempotent/open-world annotations, discovery reads before mutations, safe partial writes, real stdio contract tests, and `docs/help/mcp-server.md` updates.
- Exclude a capability from MCP only for a concrete documented reason (presentation-only, native OS dialog, no safe headless contract, or disproportionate destructive risk), and record that reason in the plan or completion report.

## Public Listings & No Visitor Profiles

- Maintain `docs/listings.md` whenever public listings, pitches, features, platforms, or install links change, and follow its "On each release" checklist on releases.
- Never add user profiles, sign-ups, newsletters, analytics, cookies, or `utm_*` / tracking parameters to OKF Todo or its promotion. Offer RSS/Atom feeds rather than subscriptions.

## Pre-Release Testing — Hard Rule

Automated tests are split into `Okf-Todo.Tests` (built-code service, SQLite, all stdio MCP tools, `Category=Ui` headless Playwright browser tests, and `Category=DesktopSmoke` Photino GUI tests) and `Okf-Todo.InstalledContractTests` (black-box tests against an installed Windows build). Before releasing, install the candidate build and pass both suites in `Release` mode without excluding `Category=DesktopSmoke`:

```powershell
dotnet test .\Okf-Todo.Tests\Okf-Todo.Tests.csproj -c Release
dotnet test .\Okf-Todo.InstalledContractTests\Okf-Todo.InstalledContractTests.csproj -c Release
```

## Development Approach, Git Ownership & Agent Skills

- Work in small vertical slices (one feature per change) and keep local data portable.
- Leave changes uncommitted by default; commit or push only when explicitly instructed by the user.
- Never switch away from the `main` branch unless Søren explicitly gives permission. This includes creating a new branch and switching to it.
- **Agent references:** read `docs/agents/domain.md` before exploring the codebase, `docs/agents/issue-tracker.md` before reading/writing GitHub Issues, `docs/agents/triage-labels.md` before triaging, and `.agents/skills/proofread/SKILL.md` before writing or editing any prose (`proofread` master lives in DalbyWeb; edits here are pulled back there).
- **Repository skill sync:** `.agents/skills` is the source of truth and `.claude/skills` is a committed copy for Claude Code. Never edit `.claude/skills` directly; run `.\tools\sync-claude-skills.ps1` after any `.agents/skills` edit and confirm `.\tools\sync-claude-skills.ps1 -Check` passes (enforced by `.githooks/pre-commit` once `git config core.hooksPath .githooks` is set, CI, and `ClaudeSkillsCopyTests`). When a doc procedure becomes a skill, remove the duplicate procedure from `docs/` and leave a pointer. When adding, removing, renaming, or repurposing a skill, update `docs/skills.md` in DalbyWeb (or report that it needs updating).

## When Finishing A Task

Report: files changed, what was implemented, how to run/build/test, assumptions, incomplete parts, and the explicit MCP applicability decision for every new or changed capability.
