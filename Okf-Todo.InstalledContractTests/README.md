# Installed contract tests

> This project is disabled in `Okf-Todo.slnx` by default because it requires a Windows installation of OKF Todo. Normal solution builds and test runs must not depend on which product version happens to be installed on the developer's computer.

These Windows-only black-box tests exercise only an installed OKF Todo product:

- `Okf-Todo.exe` desktop startup, Photino window creation, WebView2 UI load, and single-instance enforcement (`Category=DesktopSmoke`)
- `Okf-Todo.exe --okf-command`
- `Okf-Todo.exe --mcp`
- `okf\todo-database\index.md` and its installed context files
- disposable SQLite databases created under the test runner's temporary directory

The project has no references to OKF Todo application projects. It must not use repository documentation, publish output, installer staging, or the user's normal database as product context.

The suite contains five tracks:

1. Installed Photino desktop startup (`Category=DesktopSmoke`), verifying that the installed `Okf-Todo.exe` opens a visible desktop window, loads `index.html` in WebView2, and blocks a second GUI launch while preserving personal preferences.
2. Opt-in 16-chapter interactive full-GUI showcase (`Category=DesktopShowcase`), driving the live installed Photino + WebView2 desktop window over CDP through first-run sample data, list management, `F1`/`F2`/`F3`/`F8`/`F9` shortcuts, TinyMCE HTML + `app://image/<id>`, Markdown WYSIWYG/source, checklists, SHA-256 attachments, cross-list relationships, Timeline comments/filters, triage views, Compact/Expanded filters, selection mode, HTML/Markdown inventory export copy, lifecycle locks, reversible Trash, Dark mode, and offline Help.
3. MCP task insertion and replacement updates through the official .NET MCP client.
4. Supported OKF command insertion and replacement updates, including adding an attachment.
5. OKF-guided direct SQLite insertion and updates, including a BLOB attachment. These tests explicitly prove that direct database writes bypass automatic application history.

## Run against the default installation

Close any open OKF Todo window first so the desktop smoke test can launch the installed window:

```cmd
dotnet test .\Okf-Todo.InstalledContractTests\Okf-Todo.InstalledContractTests.csproj -c Release
```

The default installation root is `%LOCALAPPDATA%\Programs\Okf-Todo`.

## Run against another installation directory

```cmd
set OKF_TODO_INSTALL_DIR=C:\Path\To\Installed\Okf-Todo
dotnet test .\Okf-Todo.InstalledContractTests\Okf-Todo.InstalledContractTests.csproj -c Release
```

The unified installed executable and OKF bundle are mandatory. Missing installed files fail environment validation rather than skipping tests.

## Run the interactive full-GUI showcase (`Fast` or `Watch`)

Use `tools\run-installed-contract-tests.ps1` to target the default Inno Setup folder (`-Installer`), the Microsoft Store package (`-MsStore`), or a built setup executable (`-BuiltInstaller`), and choose how the GUI tests run:

```powershell
# Print all parameters and detected local installations
.\tools\run-installed-contract-tests.ps1

# Run all contract tracks + the 16-chapter GUI showcase as fast as possible
.\tools\run-installed-contract-tests.ps1 -MsStore -FullGui

# Watch the 16-chapter GUI showcase at human pace (with live chapter HUD and spotlight ring)
.\tools\run-installed-contract-tests.ps1 -MsStore -Watch -GuiOnly
.\tools\run-installed-contract-tests.ps1 -BuiltInstaller -Watch -GuiDelayMs 800 -GuiOnly
```

You can also enable the showcase directly with environment variables (`OKF_TODO_GUI_MODE=Fast` or `Watch`, and optional `OKF_TODO_GUI_DELAY_MS` for `Watch` mode). When `OKF_TODO_GUI_MODE` is unset or `Smoke`, xUnit skips `Category=DesktopShowcase` so default `dotnet test` runs stay fast.

See [Installed contract test user stories](../docs/testing/installed-contract-test-user-stories.md) for the business scenarios covered by the suite.

See [Enable or disable the installed contract tests](../docs/testing/installed-contract-tests.md) for the solution commands and the difference between normal and installed-product test runs.
