# AGENTS.md Instructions

Respond to the user in English by default.

## Project

This repository contains a personal local developer/internal support task system.

The system is a local-first desktop app based on Photino, SQLite, EF Core, and a static HTML/CSS/JavaScript UI.

## Product Source Of Truth

Read these before implementing product changes:

```text
/docs/PRD.md
/docs/DATA_MODEL.md
/docs/IMPLEMENTATION_PLAN.md
```

Those files are authoritative for product behavior, data model rules, lifecycle behavior, lookup behavior, and implementation sequence.

Keep `AGENTS.md` focused on how coding agents such as Codex and Claude Code should work in this repo. Do not duplicate detailed product requirements here unless they are needed as stable repo operating constraints.

## Help Audience — Hard Rule

`docs/help/using-okf-todo.md`, `docs/help/okf-layer.md`, and `docs/help/mcp-server.md` are end-user guides and are the canonical source for the application's offline Help.

- Write `docs/help/using-okf-todo.md` for a person using the desktop application to capture, organize, find, update, complete, recover, and protect work. Explain behavior from the user's perspective, follow the order in which users encounter the interface, use exact current UI labels, and keep implementation details out of the main workflow.
- **Strict product-guide maintenance rule:** every change to user-visible behavior covered by `docs/help/using-okf-todo.md` must update that guide in the same change. This includes changes to task creation, saving, fields, editor behavior, lists, views, search, filters, sorting, selection, lifecycle actions, Trash, preferences, backup, attachments, relationships, comments, Timeline, labels, shortcuts, or navigation. Treat a feature change without the corresponding guide update as incomplete.
- Write `docs/help/okf-layer.md` and `docs/help/mcp-server.md` for a user who wants to use a harness such as Codex or Claude Code to turn customer email, support transcripts, notes, logs, and similar source material into useful artifacts.
- In those two integration guides, lead with outcomes, practical workflows, prompt examples, review and approval steps, privacy guidance, and current product boundaries.
- Preserve the draft-review-save-verify workflow: analyze first, let the user review, require explicit approval for writes, and verify saved results.
- Explain OKF as the context layer and MCP as the optional local action bridge. Do not imply that either component is an AI model, email connector, or autonomous ingestion service.
- Do not make schemas, JSON envelopes, CLI commands, source builds, database paths, or other implementation details prerequisites for understanding or using the guides. The OKF entry-file path is the required exception: put the concrete installed and source-checkout `index.md` paths at the top of the OKF guide.
- Keep necessary technical material in clearly marked advanced-reference sections and link to the detailed OKF or command documentation instead of allowing it to dominate the user guidance.
- When changing related OKF or MCP implementation details, update the applicable integration guide without changing its end-user target.
- **Strict synchronization rule:** every change to any canonical Help Markdown file must update the in-program offline Help in the same change. These canonical files must be copied unchanged into build and publish output; never maintain a separately edited Help copy under `wwwroot`.
- After changing any canonical Help file, build the desktop project and verify that the corresponding file under the normal application output `wwwroot/help` directory exactly matches the canonical source. Treat a documentation-only diff without this verification as incomplete. A temporary or alternate validation output does not count as updating the program Help; refresh the normal application output and any publish or installer artifact included in the task.

## Technology Assumptions

- Modern .NET / C#.
- Photino desktop application.
- SQLite.
- EF Core unless the existing implementation has made another explicit choice.
- Dependency injection.
- Windows development environment.
- PowerShell or Windows cmd for command examples.

## Coding Style

- Use dependency injection.
- Do not use `Console.WriteLine` in application code.
- Use logging abstractions where logging is needed.
- Keep business rules in services, not scattered through UI event handlers.
- Use stable lookup `Code` values for application logic.
- Use lookup `Name` values only for display.
- Prefer readable, boring code over clever abstractions.

## Frontend

- Keep the UI static under `Okf-Todo/wwwroot`.
- Do not add npm, Vite, Vue, React, or a bundler unless explicitly requested.
- Use local `Okf-Todo/wwwroot/js/jquery.min.js`.
- Put app code in `Okf-Todo/wwwroot/js/app.js`.
- Put styles in `Okf-Todo/wwwroot/css/app.css`.

## Photino Startup

- It is expected that the desktop UI loads from `http://localhost:<port>/index.html`; this is the local Photino static file server, not the internet.
- For blank-window diagnostics, distinguish these cases:
  - Static server not ready: no successful `GET /index.html`.
  - WebView navigation hang: server readiness probe succeeds, `PhotinoWindow.Load(...)` logs, but no `GET /index.html?...` follows.
  - Frontend/bridge issue: HTML/CSS/JS load, but no app bridge log or the UI shows a bridge timeout.
- For this app, keep the startup pattern:
  - start `PhotinoServer.CreateStaticFileServer`
  - probe `/index.html`
  - load `index.html?v=<timestamp>` in Photino to force fresh WebView navigation
  - use `ILogger`, not `Console.WriteLine`

## Entity Naming

Use `TaskItem` as the C# entity name instead of `Task` to avoid confusion with `System.Threading.Tasks.Task`.

## Database Migrations

- Apply pending EF Core migrations at application startup before seeding or normal data access.
- Do not use `EnsureCreated()` in application startup.
- Include a reviewed migration and refreshed OKF bundle with every committed physical schema change.
- Treat `InitialCreate` as the earliest supported database version; no pre-migration database compatibility is required.

## Installation Data Safety — Hard Rule

- Installation, upgrade, repair, and uninstallation must never overwrite, replace, bundle, move, or delete a user database.
- Keep application payloads separate from `%LOCALAPPDATA%\Okf-Todo\okf-todo.db` and any custom database path.
- Every installer and package build must fail if its staged payload contains a SQLite database or if installer logic targets the managed database path.
- Database replacement is allowed only through the application's explicit restore or reset workflows, with their validation, confirmation, and safety-backup rules.

## Microsoft Store, Inno Setup, And Release Artwork — Hard Rule

- Always use `C:\git\Okf-Todo\Okf-Todo\Resources\Okf-Todo-icon.png` (`Okf-Todo/Resources/Okf-Todo-icon.png` in the GitHub repository) as the source icon for the desktop application, Microsoft Store/MSIX package, and Inno Setup installer.
- Keep `Okf-Todo/wwwroot/favicon.ico` synchronized with that source icon. It is the shared icon input for the .NET executable and Photino window, Inno Setup, and generated MSIX visual assets.
- After changing the source icon, regenerate the multi-size ICO and verify the Release build, the Inno Setup installer icon, and the generated Microsoft Store/MSIX assets all use the updated mark.
- Always use `C:\git\Okf-Todo\docs\images\okf-todo-task-workspace.png` (`docs/images/okf-todo-task-workspace.png` in the GitHub repository) for the Microsoft Store listing.
- For every new release, regenerate this screenshot with `docs/images/screenshots/capture.ps1` and check that it represents the current released task workspace.

## OKF Database Context

- After every database-design change, use the repo-local `compile-okf-context` skill.
- Database-design changes include EF entities or mappings, tables, columns, keys, relationships, indexes, constraints, delete behavior, lookup schema, and database initialization rules.
- Regenerate and validate the OKF bundle under `docs/okf/todo-database` in the same change.
- Do not treat a successful application build as proof that the OKF bundle is current.

## MCP Feature Parity — Hard Rule

Treat MCP as a broad secondary or primary way to use OKF Todo. Every new or changed application feature must include an explicit MCP applicability decision in the same change.

- When the capability makes sense in a headless task workflow, expose it through MCP in the same change. Reuse the application service and command validation layer; add accurate read-only, destructive, idempotent, and open-world annotations; update the real stdio MCP contract tests; and update `docs/help/mcp-server.md` plus the normal in-program Help output.
- Provide the discovery and read operations an MCP client needs to use a write operation safely. Do not expose a mutation that requires the client to guess identifiers, lookup codes, current values, or related state.
- Preserve the draft-review-approve-write-verify workflow. Prefer safe partial mutations when complete replacement could erase unrelated data.
- Do not mirror a UI control merely because it exists. Native dialogs, presentation-only behavior, application preferences, and environment-wide or irreversible maintenance operations may remain desktop-only unless a deliberate safe headless contract is designed.
- A feature may be excluded from MCP only for a concrete reason such as being presentation-only, requiring native user interaction, lacking a safe headless contract, or creating disproportionate destructive risk. Record that reason in the implementation plan or task completion report. Never omit MCP consideration silently.

## Public Listings

- `docs/listings.md` is the inventory of every public place that describes OKF Todo: stores, registries, directories, articles, and feeds.
- When a change adds, changes, or removes a public listing, or changes the pitch, features, platforms, or install links that listings describe, update `docs/listings.md` in the same change.
- On each release, follow its "On each release" checklist, and report any listing that still needs a manual update.

## Pre-Release Testing — Hard Rule

Automated testing is split into two suites:

1. `Okf-Todo.Tests`: all tests of the built source code (service, database, all 40 stdio MCP tools, 59 headless Playwright browser UI tests under `Category=Ui`, and the real Photino desktop GUI tests under `Category=DesktopSmoke`).
2. `Okf-Todo.InstalledContractTests`: black-box tests against an installed Windows copy (`%LOCALAPPDATA%\Programs\Okf-Todo` or `OKF_TODO_INSTALL_DIR`).

Before releasing a new version, install the candidate Windows build, ensure no personal OKF Todo window is open, and run both suites in `Release` mode (without excluding `Category=DesktopSmoke`):

```powershell
dotnet test .\Okf-Todo.Tests\Okf-Todo.Tests.csproj -c Release
dotnet test .\Okf-Todo.InstalledContractTests\Okf-Todo.InstalledContractTests.csproj -c Release
```

Both suites, including all `Category=DesktopSmoke` Photino desktop tests, must pass before publishing a release.

## No Visitor Profiles

- Never add anything to OKF Todo or its promotion that asks users or visitors to create a profile, sign up, or have their information stored: no email sign-ups, newsletters, analytics, cookies, or UTM and other tracking parameters. OKF Todo's message is local-first with no accounts.
- Linking to GitHub Issues, Discussions, or release feeds is fine, even though posting on GitHub needs an account. Offer RSS/Atom feeds for following releases, not subscriptions.

## Development Approach

- Use small vertical slices: change one feature at a time rather than several in one change.
- Keep local data portable.

## Git Ownership

Agents must leave changes uncommitted for review by default, and may commit or push only when the user explicitly commands it.

## Agent skills

### Issue tracker

Use GitHub Issues for work tickets. Before reading or writing tickets,
read `docs/agents/issue-tracker.md`.

### Triage labels

Use the five default triage labels. Before triaging issues,
read `docs/agents/triage-labels.md`.

### Domain docs

Use a single-context layout. Before exploring the codebase,
read `docs/agents/domain.md`.

### Writing

For any prose, including end-user Help, README files, release notes,
documentation, and listing text, use the repository's `proofread` skill.

### Repository skill copy

`.agents/skills` is the source of truth for repository skills. `.claude/skills`
is a committed copy for Claude Code.

- Never edit `.claude/skills` directly.
- After every change under `.agents/skills`, run `.\tools\sync-claude-skills.ps1`
  in the same change.
- Before finishing, confirm that `.\tools\sync-claude-skills.ps1 -Check` passes.
  The pre-commit hook in `.githooks/pre-commit` runs the same check on every
  commit that touches the skills; each clone turns it on with
  `git config core.hooksPath .githooks`.
- When an instruction file's procedure becomes a skill, remove it from `docs/` in the same change: delete the file, or, when it also holds design or history, remove the procedure and leave a pointer to the skill. Update every link to it. Don't keep two copies of a procedure.
- The list of every skill in use, for this repository, DalbyWeb and Søren's user skills, is in the maintainer's DalbyWeb repository (`docs/skills.md`). When a skill here is added, removed, renamed or changes purpose, update that list in the same task, or report that it needs updating.
- `proofread` is maintained in the maintainer's private DalbyWeb repository and
  copied here. Edits here are welcome; the maintainer pulls them into the master
  before the next update. Its DalbyWeb notes refer to files that exist only
  there.

## When Finishing A Task

Report:

- Files changed.
- What was implemented.
- How to run/build/test.
- Any assumptions.
- Any incomplete parts.
- The MCP applicability decision for every new or changed application capability, including what was exposed or the concrete reason it remains desktop-only.
