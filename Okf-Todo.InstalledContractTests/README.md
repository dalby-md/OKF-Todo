# Installed contract tests

> This project (`net10.0-windows`) stays outside `Okf-Todo.slnx` on purpose so cross-platform solution builds and CI do not depend on a local Windows installation of OKF Todo. Run it directly with `dotnet test` below rather than adding it to `Okf-Todo.slnx`.

These Windows-only black-box tests exercise an installed OKF Todo copy through its public contracts ([ADR 0003](../docs/adr-0003-installed-contract-tests.md)):

- `Okf-Todo.exe` desktop startup, Photino window creation, WebView2 UI load, and per-database single-instance enforcement (`Category=DesktopSmoke`)
- `Okf-Todo.exe --okf-command`
- `Okf-Todo.exe --mcp`
- `okf\todo-database\index.md` and its reachable installed context files
- disposable SQLite databases and preferences created under the test runner's temporary directory

The project has no references to OKF Todo application projects and never opens repository documentation, publish output, installer staging, or your personal database.

## Test tracks

1. **Installed Photino desktop startup (`InstalledDesktopSmokeCases.cs`, `Category=DesktopSmoke`):** verifies visible window creation, WebView2 `index.html` load, and per-database single-instance enforcement against a disposable `--database-path` and `--preferences-path`.
2. **Opt-in 16-chapter interactive GUI showcase (`InstalledDesktopShowcaseCases.cs`, `Category=DesktopShowcase`):** drives the live installed Photino + WebView2 window over CDP through first-run sample data, list management, `F1`/`F2`/`F3`/`F8`/`F9` shortcuts, TinyMCE HTML + `app://image/<id>`, Markdown WYSIWYG/source, checklists, SHA-256 attachments, cross-list relationships, Timeline comments/filters, triage views, Compact/Expanded filters, selection mode, HTML/Markdown inventory export copy, lifecycle locks, reversible Trash, Dark mode, and offline Help.
3. **MCP stdio workflows (`McpTaskBusinessCases.cs`):** verifies initialization safety instructions, lookup discovery, `task_create`, `task_update`, `task_patch`, checklists, relationships, attachments, comments, `task_get_context`, Trash/restore, and session survival on errors through the official .NET MCP client.
4. **OKF command workflows (`OkfCommandBusinessCases.cs`):** verifies task creation, replacement updates preserving read fields, attachments, and automatic history via `--okf-command`.
5. **OKF-guided direct SQLite capability (`OkfSqliteKnowledgeCases.cs`):** constructs raw parameterized SQLite task and BLOB attachment inserts/updates from installed OKF table definitions and confirms raw writes bypass automatic history.
6. **Cross-layer and cross-path parity (`Adr0003CrossLayerAndParityCases.cs`):** crawls every installed OKF link from `index.md`, verifies MCP vs `--okf-command` equivalence (invalid input, missing tasks, restart persistence), and checks live SQLite schemas against installed OKF table/column/FK/index descriptions.

## Run against the default installation

Before a desktop test starts OKF Todo, the runner checks that the executable matches the installed DLL and that the DLL declares `OkfTodo.DesktopTestIsolation` version `1`. An older or mismatched installation fails this check before the runner opens a window. Use a current build for desktop tests.

Each desktop test uses a new temporary directory for SQLite, settings, backups and WebView2. You can leave your personal window open. Avoid editing personal tasks or settings during the run. Changes to the personal database, its SQLite sidecars, preferences, pending database operations or files in the default **Backups** folder fail the test, even when another process made the change. The runner checks file metadata and never restores or deletes personal files. It does not read your preferences to locate custom backup folders.

Run the standard checks from the repository root.

```powershell
dotnet test .\Okf-Todo.InstalledContractTests\Okf-Todo.InstalledContractTests.csproj -c Release
```

The default installation root is `%LOCALAPPDATA%\Programs\Okf-Todo`. Missing installed files fail environment validation rather than skipping tests.

## Run against another installation directory

```powershell
$env:OKF_TODO_INSTALL_DIR = 'C:\Path\To\Installed\Okf-Todo'
dotnet test .\Okf-Todo.InstalledContractTests\Okf-Todo.InstalledContractTests.csproj -c Release
Remove-Item Env:OKF_TODO_INSTALL_DIR
```

## Run the interactive full-GUI showcase (`Fast` or `Watch`)

Use `tools\run-installed-contract-tests.ps1` to target the default Inno Setup folder (`-Installer`), the Microsoft Store package (`-MsStore`), or a built setup executable (`-BuiltInstaller`):

```powershell
# Print parameters and detected local installations
.\tools\run-installed-contract-tests.ps1

# Run all contract tracks + the 16-chapter GUI showcase at full speed
.\tools\run-installed-contract-tests.ps1 -MsStore -FullGui

# Watch the 16-chapter GUI showcase at human pace (with live chapter HUD and spotlight ring)
.\tools\run-installed-contract-tests.ps1 -MsStore -Watch -GuiOnly
.\tools\run-installed-contract-tests.ps1 -BuiltInstaller -Watch -GuiDelayMs 800 -GuiOnly
```

You can also set `OKF_TODO_GUI_MODE` (`Fast` or `Watch`) and optional `OKF_TODO_GUI_DELAY_MS` directly. When `OKF_TODO_GUI_MODE` is unset or `Smoke`, xUnit skips `Category=DesktopShowcase` so standard pre-release `dotnet test` runs stay fast.
