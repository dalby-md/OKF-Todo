# Browser UI tests

The browser UI tests exercise the real files from `Okf-Todo/wwwroot` in Microsoft Edge through Playwright. The browser bridge is connected to the application's real `BridgeMessageHandler`, services, EF Core model, and a temporary SQLite database.

The tests never open the user's OKF Todo database. Each run creates an isolated database under the system temporary directory and deletes it afterwards.

Run the UI tests on Windows with Microsoft Edge installed:

```cmd
dotnet test .\Okf-Todo.UiTests\Okf-Todo.UiTests.csproj -c Release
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
