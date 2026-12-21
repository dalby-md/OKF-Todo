# Browser and desktop UI tests

The UI tests live under `Okf-Todo.Tests/Ui` (`Category=Ui`) and run automatically as part of `Okf-Todo.Tests`. Headless browser tests exercise the compiled `wwwroot` output from `Okf-Todo/bin/<Configuration>/net10.0/wwwroot` in Microsoft Edge through Playwright, connecting the frontend bridge to the application's real `BridgeMessageHandler`, services, EF Core model, and a temporary SQLite database.

Two `Category=DesktopSmoke` tests in `Okf-Todo.Tests` start the real compiled desktop executable (`Okf-Todo.exe`) with isolated `--database-path` and `--preferences-path` arguments. `PhotinoDesktopApp_RealWorldEndToEndCoversNativeBridgeCustomSchemeMutexAndLifecycle` also isolates `WEBVIEW2_USER_DATA_FOLDER`, attaches Playwright to the live Photino WebView2 window over the Chrome DevTools Protocol, and verifies the desktop boundaries that headless browser tests cannot reach:

- Native Photino WebView2 messaging (`window.external.sendMessage` / `window.chrome.webview`), without the HTTP test adapter.
- Single-instance mutex behavior per database path (a second desktop launch against the same database exits immediately while `--okf-command` still runs, and an open personal OKF Todo window does not block isolated `--database-path` test runs).
- Custom `app://image/<id>` rendering through `PhotinoWindow.RegisterCustomSchemeHandler` under the active Content Security Policy.
- File attachments, real typing inside TinyMCE, the **Unsaved changes** warning dialog, keyboard shortcuts (`F9`, `F1`, `Escape`), live database-path substitution in offline Help, and window-close preference persistence.

The tests never open or modify the user's personal OKF Todo database or preferences file. Each run creates isolated files under the system temporary directory and deletes them afterwards.

Run the full built-code test suite (service, MCP, Playwright browser, and Photino desktop GUI tests):

```powershell
dotnet test .\Okf-Todo.Tests\Okf-Todo.Tests.csproj -c Release
```

To run only the UI tests (headless browser + interactive Photino desktop GUI):

```powershell
dotnet test .\Okf-Todo.Tests\Okf-Todo.Tests.csproj -c Release --filter "Category=Ui"
```

To run only the real Photino desktop smoke tests against the latest compiled build (`Okf-Todo\bin\Release\net10.0\Okf-Todo.exe`, building automatically if needed):

```powershell
dotnet test .\Okf-Todo.Tests\Okf-Todo.Tests.csproj -c Release --filter "Category=DesktopSmoke"
```

To run the interactive Photino desktop GUI test against a freshly staged or installed build (such as `artifacts\installer\staging\core` after `.\installer\build-installer.ps1`, or `%LOCALAPPDATA%\Programs\Okf-Todo`), set `OKF_TODO_INSTALL_DIR` (or `OKF_TODO_TEST_APPLICATION_PATH`):

```powershell
$env:OKF_TODO_INSTALL_DIR = "$PWD\artifacts\installer\staging\core"
dotnet test .\Okf-Todo.Tests\Okf-Todo.Tests.csproj -c Release --filter "FullyQualifiedName~PhotinoDesktopApp_"
Remove-Item Env:OKF_TODO_INSTALL_DIR
```

To run only the headless browser UI tests (even while OKF Todo is open):

```powershell
dotnet test .\Okf-Todo.Tests\Okf-Todo.Tests.csproj -c Release --filter "Category=Ui&Category!=DesktopSmoke"
```

To run only the fast service, database, and 40-tool stdio MCP tests (~12 seconds, even while OKF Todo is open):

```powershell
dotnet test .\Okf-Todo.Tests\Okf-Todo.Tests.csproj -c Release --filter "Category!=Ui&Category!=DesktopSmoke"
```

## Waiting for the app

Most actions in the app finish in several steps: a click on a task fills in the title at once, then loads the editor, relationships, checklist, attachments and Timeline. A test that checks the page after the first visible change can act while the app is still working, and fails when the machine is busy.

The app sets `data-app-idle="true"` on `<body>` when no bridge request, task load, list reload, save or lifecycle action is in flight. It removes the attribute as soon as new work starts, and the work starts during the click or key press itself. After an action whose result the test depends on, call `WaitForAppIdleAsync(page)` and then assert the result directly. A newly opened page waits with `WaitForAppStartedAsync(page)`. An open dialog that waits for the user counts as idle.

Wait for a specific element only when the app has no work in flight, such as a menu opening or focus moving.

`SaveNewTask_WithoutMainSave_PersistsTaskEnablesControlsAndFocusesEditor` verifies the complete New task workflow in both HTML and Markdown modes:

1. Open the New task dialog.
2. Enter a title and select **Create task**.
3. Verify that the modal closes only after the task has been persisted and read back.
4. Verify that checklist, attachment, comment, relationship, Complete, and Cancel task controls are enabled without another save.
5. Add a checklist item, attachment, and comment.
6. Query the isolated SQLite database and verify that the task and added content were persisted.
7. Verify that the browser loaded the startup-versioned `app.js` and that no `task.update` message was sent through the main **Save** action.
8. Verify that keyboard focus moves into the active body editor when the modal closes.

`OwnershipFields_HaveIndependentPersistedVisibilityAndParticipateInOverviewSearch` verifies that:

1. Owner and Responsible are hidden by default.
2. **Show owner** and **Show responsible** are independent persisted preferences.
3. Both fields remain on the same row when enabled together, including at compact window widths.
4. Saved owner and responsible values are found by the overview text search.

`TaskDetails_MouseWheelReachesCommentsWithinTheWindow` creates a task with checklist items and a saved comment, then uses actual mouse-wheel input and scrollbar dragging to reach the bottom of task details. It verifies that the panel and scrollbar stay within the viewport, the full comment composer has space below it, and the task queue does not move. Cases cover 1909×1083, 1280×720, 1273×722 (approximately the supplied screenshot at 150% display scaling), and 820×720 with standard/enlarged interface text, HTML/Markdown editors, and light/dark themes. Audit tests keep browser scrollbars enabled so their visibility and drag behavior can be checked.
