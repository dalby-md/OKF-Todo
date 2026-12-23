using Microsoft.Playwright;

namespace Okf_Todo.UiTests;

public sealed partial class NewTaskDialogUiTests
{
    [Fact]
    public async Task TaskActionMenu_ExposesExpectedItemsAndShortcutBadgesAcrossAllTaskStates()
    {
        await RunWorkspaceTestAsync(
            "task-action-menu-matrix",
            width: 1500,
            height: 960,
            failOnConsoleErrors: true,
            test: async (page, fixture) =>
            {
                await DismissFirstRunPromptAsync(page);
                const string title = "Menu matrix task";
                await CreateTaskThroughDialogAsync(page, title);

                // 1. Clean active task on a single-list workspace.
                await TaskRowShell(page, title).Locator(".task-row-more").ClickAsync();
                Assert.Equal(
                    ["complete", "cancel", "toggle-star", "select", "trash"],
                    await GetVisibleTaskMenuActionsAsync(page));
                Assert.Equal(
                    "F9",
                    await page.Locator("#task-action-menu [data-task-action='complete'] kbd.task-action-shortcut").TextContentAsync());
                Assert.Equal(
                    "F9",
                    await page.Locator("#task-action-menu [data-task-action='complete']").GetAttributeAsync("aria-keyshortcuts"));
                Assert.Equal(
                    "F4",
                    await page.Locator("#task-action-menu [data-task-action='toggle-star'] kbd.task-action-shortcut").TextContentAsync());
                Assert.Equal(
                    "F4",
                    await page.Locator("#task-action-menu [data-task-action='toggle-star']").GetAttributeAsync("aria-keyshortcuts"));
                Assert.Equal(
                    "F6",
                    await page.Locator("#task-action-menu [data-task-action='select'] kbd.task-action-shortcut").TextContentAsync());
                Assert.Equal(
                    "F6",
                    await page.Locator("#task-action-menu [data-task-action='select']").GetAttributeAsync("aria-keyshortcuts"));
                Assert.False(await page.Locator("#task-action-menu [data-task-menu-divider='organize']").IsHiddenAsync());
                Assert.False(await page.Locator("#task-action-menu [data-task-menu-divider='danger']").IsHiddenAsync());
                await page.Keyboard.PressAsync("Escape");

                // 2. Dirty open active task -> Save (F8) appears and pressing F8 while open saves it.
                const string updatedTitle = "Menu matrix task saved via F8";
                await page.Locator("#task-title").FillAsync(updatedTitle);
                Assert.Equal("Unsaved changes", await page.Locator("#save-status").TextContentAsync());

                await page.Locator(".task-row-shell .task-row-more").First.ClickAsync();
                Assert.Equal(
                    ["save", "complete", "cancel", "toggle-star", "select", "trash"],
                    await GetVisibleTaskMenuActionsAsync(page));
                Assert.Equal(
                    "F8",
                    await page.Locator("#task-action-menu [data-task-action='save'] kbd.task-action-shortcut").TextContentAsync());
                Assert.Equal(
                    "F8",
                    await page.Locator("#task-action-menu [data-task-action='save']").GetAttributeAsync("aria-keyshortcuts"));

                await page.Keyboard.PressAsync("F8");
                await WaitForAppIdleAsync(page);
                Assert.True(await page.Locator("#task-action-menu").IsHiddenAsync());
                Assert.Equal("Saved", await page.Locator("#save-status").TextContentAsync());
                Assert.Equal(1, await TaskRowShell(page, updatedTitle).CountAsync());

                // 3. Waiting task + second list -> Clear waiting and Move to list appear.
                await page.Locator("#waiting-text").FillAsync("Vendor response");
                await page.Locator("#save-button").ClickAsync();
                await WaitForAppIdleAsync(page);
                await fixture.SendBridgeAsync("taskList.create", new { name = "Support" });
                await page.ReloadAsync(new PageReloadOptions { WaitUntil = WaitUntilState.DOMContentLoaded });
                await WaitForAppStartedAsync(page);

                await TaskRowShell(page, updatedTitle).Locator(".task-row-more").ClickAsync();
                Assert.Equal(
                    ["complete", "clear-waiting", "cancel", "toggle-star", "move-list", "select", "trash"],
                    await GetVisibleTaskMenuActionsAsync(page));
                Assert.Equal(
                    "Move to list",
                    await page.Locator("#task-action-menu [data-task-action='move-list'] span:last-child").TextContentAsync());
                await page.Keyboard.PressAsync("Escape");

                // 4. Completed task -> Reopen replaces Complete/Clear waiting/Cancel.
                var taskId = int.Parse((await TaskRowShell(page, updatedTitle).GetAttributeAsync("data-task-id"))!);
                await fixture.SendBridgeAsync("task.complete", new { id = taskId });
                await OpenTaskViewAsync(page, "completed", "Completed");
                await TaskRowShell(page, updatedTitle).Locator(".task-row-more").ClickAsync();
                Assert.Equal(
                    ["reopen", "toggle-star", "move-list", "select", "trash"],
                    await GetVisibleTaskMenuActionsAsync(page));
                await page.Keyboard.PressAsync("Escape");

                // 5. Cancelled task -> Reopen is also offered.
                await fixture.SendBridgeAsync("task.reopen", new { id = taskId });
                await fixture.SendBridgeAsync("task.cancel", new { id = taskId });
                await OpenTaskViewAsync(page, "all", "All");
                await TaskRowShell(page, updatedTitle).Locator(".task-row-more").ClickAsync();
                Assert.Equal(
                    ["reopen", "toggle-star", "move-list", "select", "trash"],
                    await GetVisibleTaskMenuActionsAsync(page));

                // 6. Trash task -> Restore, Select task, Delete permanently (organize divider hidden).
                await page.Locator("#task-action-menu [data-task-action='trash']").ClickAsync();
                await WaitForAppIdleAsync(page);
                await OpenTaskViewAsync(page, "trash", "Trash", dispatchClick: true);
                await TaskRowShell(page, updatedTitle).Locator(".task-row-more").ClickAsync();
                Assert.Equal(
                    ["restore", "select", "delete-permanently"],
                    await GetVisibleTaskMenuActionsAsync(page));
                Assert.True(await page.Locator("#task-action-menu [data-task-menu-divider='organize']").IsHiddenAsync());
                Assert.False(await page.Locator("#task-action-menu [data-task-menu-divider='danger']").IsHiddenAsync());
                await page.Keyboard.PressAsync("Escape");

                // 7. Verify Dark theme and offline F1 Help documentation.
                await OpenAppearancePreferencesAsync(page);
                await page.Locator("[data-preference-select='color-scheme'] .preference-choice[data-value='DARK']").ClickAsync();
                await WaitForAppIdleAsync(page);
                await WaitForDarkThemeAsync(page);
                await page.Locator("#settings-close-button").ClickAsync();
                await page.Locator("#settings-overlay").WaitForAsync(new() { State = WaitForSelectorState.Hidden });

                await page.Keyboard.PressAsync("F1");
                await page.Locator("#help-overlay:not([hidden])").WaitForAsync();
                await page.WaitForFunctionAsync(
                    "() => document.querySelector('#help-content')?.textContent?.includes('Clear waiting') === true");
                var helpText = await page.Locator("#help-content").TextContentAsync() ?? string.Empty;
                Assert.Contains("Select task", helpText);
            });
    }

    [Fact]
    public async Task TaskActionMenu_ExecutesLifecycleStarSelectAndWaitingActionsOnUnselectedRow()
    {
        await RunWorkspaceTestAsync(
            "task-action-menu-unselected-row",
            installClock: true,
            width: 1500,
            height: 960,
            failOnConsoleErrors: true,
            test: async (page, fixture) =>
            {
                await HoldUndoTimerAsync(page);
                await DismissFirstRunPromptAsync(page);
                const string primaryTitle = "Primary editor task";
                const string secondaryTitle = "Secondary queue task";
                await CreateTaskThroughDialogAsync(page, primaryTitle);
                await CreateTaskThroughDialogAsync(page, secondaryTitle);

                // secondaryTitle is currently selected after creation; give it a waiting target through the UI.
                var secondaryId = int.Parse((await TaskRowShell(page, secondaryTitle).GetAttributeAsync("data-task-id"))!);
                await page.Locator("#waiting-text").FillAsync("Customer log");
                await page.Locator("#save-button").ClickAsync();
                await WaitForAppIdleAsync(page);
                Assert.Equal(1, await TaskRowShell(page, secondaryTitle).Locator(".task-badge-waiting").CountAsync());

                // Select primaryTitle and leave an unsaved edit in #task-title.
                await TaskRowShell(page, primaryTitle).Locator(".task-row").ClickAsync();
                await WaitForAppIdleAsync(page);
                const string dirtyPrimaryTitle = "Primary editor task (draft edit)";
                await page.Locator("#task-title").FillAsync(dirtyPrimaryTitle);
                Assert.Equal("Unsaved changes", await page.Locator("#save-status").TextContentAsync());

                // 1. Star and Clear waiting on unselected secondaryTitle without disturbing dirty primaryTitle.
                await TaskRowShell(page, secondaryTitle).Locator(".task-row-more").ClickAsync();
                await page.Locator("#task-action-menu [data-task-action='toggle-star']").ClickAsync();
                await WaitForAppIdleAsync(page);
                Assert.Equal(
                    "true",
                    await TaskRowShell(page, secondaryTitle).Locator(".task-row-star-button").GetAttributeAsync("aria-pressed"));
                Assert.Equal(dirtyPrimaryTitle, await page.Locator("#task-title").InputValueAsync());

                await TaskRowShell(page, secondaryTitle).Locator(".task-row-more").ClickAsync();
                await page.Locator("#task-action-menu [data-task-action='clear-waiting']").ClickAsync();
                await WaitForAppIdleAsync(page);
                Assert.Contains("task.waiting.clear", fixture.BridgeMessageTypes);
                Assert.Equal(0, await TaskRowShell(page, secondaryTitle).Locator(".task-badge-waiting").CountAsync());
                Assert.Equal(dirtyPrimaryTitle, await page.Locator("#task-title").InputValueAsync());
                Assert.Equal("Unsaved changes", await page.Locator("#save-status").TextContentAsync());

                // 2. Re-add waiting on secondaryTitle, then Complete it from row menu:
                //    first triggers Unsaved changes guard on primaryTitle, then Clear waiting? dialog for secondaryTitle.
                await fixture.SendBridgeAsync("task.waiting.add", new
                {
                    taskId = secondaryId,
                    label = "CAB approval"
                });
                await page.EvaluateAsync("() => document.querySelector('#task-search').dispatchEvent(new Event('input'))");
                // Reload tasks cleanly after saving via Unsaved changes dialog when completing secondaryTitle.
                await page.Locator("#save-button").ClickAsync();
                await WaitForAppIdleAsync(page);
                Assert.Equal(1, await TaskRowShell(page, secondaryTitle).Locator(".task-badge-waiting").CountAsync());

                // Dirty primaryTitle again: completing unselected secondaryTitle in default Stay-in-view mode
                // leaves primaryTitle untouched with its unsaved edits and shows the Clear waiting? dialog for secondaryTitle.
                const string savedPrimaryTitle = "Primary editor task (unsaved while completing other)";
                await page.Locator("#task-title").FillAsync(savedPrimaryTitle);
                await TaskRowShell(page, secondaryTitle).Locator(".task-row-more").ClickAsync();
                await page.Locator("#task-action-menu [data-task-action='complete']").ClickAsync();

                await page.Locator("#complete-wait-overlay:not([hidden])").WaitForAsync();
                Assert.Equal("CAB approval", await page.Locator("#complete-wait-target").TextContentAsync());
                await page.Locator("#complete-wait-clear-button").ClickAsync();
                await WaitForAppIdleAsync(page);

                Assert.Equal("Active", await page.Locator("#task-list-title").TextContentAsync());
                Assert.Equal(savedPrimaryTitle, await page.Locator("#task-title").InputValueAsync());
                Assert.Equal("Unsaved changes", await page.Locator("#save-status").TextContentAsync());
                Assert.Equal(0, await TaskRowShell(page, secondaryTitle).CountAsync());
                await page.Locator("#task-undo-toast:not([hidden])").WaitForAsync();
                Assert.Equal("Task completed", await page.Locator("#task-undo-message").TextContentAsync());

                // Save primaryTitle, then Undo secondaryTitle completion from toast (also restores waiting target!).
                await page.Locator("#save-button").ClickAsync();
                await WaitForAppIdleAsync(page);
                await page.Clock.FastForwardAsync(16_000);
                Assert.True(await page.Locator("#task-undo-button").IsVisibleAsync());
                await page.Locator("#task-undo-button").ClickAsync();
                await WaitForAppIdleAsync(page);
                Assert.Equal(1, await TaskRowShell(page, secondaryTitle).CountAsync());
                Assert.Equal(1, await TaskRowShell(page, secondaryTitle).Locator(".task-badge-waiting").CountAsync());

                // Complete secondaryTitle again so we can exercise Reopen from the row menu in All view.
                await TaskRowShell(page, secondaryTitle).Locator(".task-row-more").ClickAsync();
                await page.Locator("#task-action-menu [data-task-action='complete']").ClickAsync();
                await page.Locator("#complete-wait-overlay:not([hidden])").WaitForAsync();
                await page.Locator("#complete-wait-clear-button").ClickAsync();
                await WaitForAppIdleAsync(page);
                Assert.Equal(0, await TaskRowShell(page, secondaryTitle).CountAsync());

                // 3. Reopen secondaryTitle from All view while savedPrimaryTitle is selected.
                await OpenTaskViewAsync(page, "all", "All");
                await TaskRowShell(page, savedPrimaryTitle).Locator(".task-row").ClickAsync();
                await WaitForAppIdleAsync(page);

                await TaskRowShell(page, secondaryTitle).Locator(".task-row-more").ClickAsync();
                await page.Locator("#task-action-menu [data-task-action='reopen']").ClickAsync();
                await WaitForAppIdleAsync(page);
                Assert.Equal("Active", await page.Locator("#task-list-title").TextContentAsync());
                Assert.Equal(secondaryTitle, await page.Locator("#task-title").InputValueAsync());

                // 4. Cancel secondaryTitle from row menu while savedPrimaryTitle is selected (stays in Active with Undo toast).
                await TaskRowShell(page, savedPrimaryTitle).Locator(".task-row").ClickAsync();
                await WaitForAppIdleAsync(page);
                await TaskRowShell(page, secondaryTitle).Locator(".task-row-more").ClickAsync();
                await page.Locator("#task-action-menu [data-task-action='cancel']").ClickAsync();
                await WaitForAppIdleAsync(page);
                Assert.Equal("Active", await page.Locator("#task-list-title").TextContentAsync());
                Assert.Equal(savedPrimaryTitle, await page.Locator("#task-title").InputValueAsync());
                Assert.Equal(0, await TaskRowShell(page, secondaryTitle).CountAsync());
                await page.Locator("#task-undo-toast:not([hidden])").WaitForAsync();
                Assert.Equal("Task cancelled", await page.Locator("#task-undo-message").TextContentAsync());

                // 5. Select task from row menu enters selection mode with that task pre-selected.
                await TaskRowShell(page, savedPrimaryTitle).Locator(".task-row-more").ClickAsync();
                await page.Locator("#task-action-menu [data-task-action='select']").ClickAsync();
                Assert.Equal("1 selected", await page.Locator("#task-list-header-count").TextContentAsync());
                Assert.True(await TaskRowShell(page, savedPrimaryTitle).Locator(".task-row-select").IsCheckedAsync());
            });
    }

    [Fact]
    public async Task TaskActionMenu_ClearWaitingFromWaitingViewFollowsTaskToReady()
    {
        await RunWorkspaceTestAsync(
            "task-action-menu-waiting-to-ready",
            width: 1440,
            height: 900,
            failOnConsoleErrors: true,
            test: async (page, fixture) =>
            {
                await DismissFirstRunPromptAsync(page);
                const string firstWaiting = "First waiting task";
                const string secondWaiting = "Second waiting task";
                await CreateTaskThroughDialogAsync(page, firstWaiting);
                await CreateTaskThroughDialogAsync(page, secondWaiting);

                var firstId = int.Parse((await TaskRowShell(page, firstWaiting).GetAttributeAsync("data-task-id"))!);
                var secondId = int.Parse((await TaskRowShell(page, secondWaiting).GetAttributeAsync("data-task-id"))!);
                await fixture.SendBridgeAsync("task.waiting.add", new { taskId = firstId, label = "Ops team" });
                await fixture.SendBridgeAsync("task.waiting.add", new { taskId = secondId, label = "DBA review" });

                await OpenTaskViewAsync(page, "waiting", "Waiting");
                Assert.Equal(2, await page.Locator("#task-list .task-row").CountAsync());
                await TaskRowShell(page, firstWaiting).Locator(".task-row").ClickAsync();
                await WaitForAppIdleAsync(page);

                // Clear waiting on unselected secondWaiting from Waiting view -> moves to Ready and selects it.
                await TaskRowShell(page, secondWaiting).Locator(".task-row-more").ClickAsync();
                await page.Locator("#task-action-menu [data-task-action='clear-waiting']").ClickAsync();
                await WaitForAppIdleAsync(page);

                Assert.Equal("Ready", await page.Locator("#task-list-title").TextContentAsync());
                Assert.Equal(secondWaiting, await page.Locator("#task-title").InputValueAsync());
                Assert.Equal("", await page.Locator("#waiting-text").InputValueAsync());

                // Return to Waiting and clear waiting on the currently selected firstWaiting task -> also moves to Ready.
                await OpenTaskViewAsync(page, "waiting", "Waiting");
                Assert.Equal(1, await page.Locator("#task-list .task-row").CountAsync());
                Assert.Equal(firstWaiting, await page.Locator("#task-title").InputValueAsync());

                await TaskRowShell(page, firstWaiting).Locator(".task-row-more").ClickAsync();
                await page.Locator("#task-action-menu [data-task-action='clear-waiting']").ClickAsync();
                await WaitForAppIdleAsync(page);

                Assert.Equal("Ready", await page.Locator("#task-list-title").TextContentAsync());
                Assert.Equal(firstWaiting, await page.Locator("#task-title").InputValueAsync());
                Assert.Equal("", await page.Locator("#waiting-text").InputValueAsync());
            });
    }

    [Fact]
    public async Task TaskActionMenu_SupportsKeyboardNavigationToggleEscapeFocusReturnAndOpenMenuF9()
    {
        await RunWorkspaceTestAsync(
            "task-action-menu-keyboard",
            width: 1440,
            height: 900,
            failOnConsoleErrors: true,
            test: async (page, _) =>
            {
                await HoldUndoTimerAsync(page);
                await DismissFirstRunPromptAsync(page);
                const string firstTitle = "Selected task stays active";
                const string secondTitle = "Menu target completed via F9";
                await CreateTaskThroughDialogAsync(page, firstTitle);
                await CreateTaskThroughDialogAsync(page, secondTitle);

                await TaskRowShell(page, firstTitle).Locator(".task-row").ClickAsync();
                await WaitForAppIdleAsync(page);
                Assert.Equal(firstTitle, await page.Locator("#task-title").InputValueAsync());

                var secondMoreButton = TaskRowShell(page, secondTitle).Locator(".task-row-more");
                await secondMoreButton.ClickAsync();
                Assert.Equal("true", await secondMoreButton.GetAttributeAsync("aria-expanded"));
                Assert.Equal("complete", await GetFocusedTaskMenuActionAsync(page));

                await page.Keyboard.PressAsync("ArrowDown");
                Assert.Equal("cancel", await GetFocusedTaskMenuActionAsync(page));

                await page.Keyboard.PressAsync("End");
                Assert.Equal("trash", await GetFocusedTaskMenuActionAsync(page));

                await page.Keyboard.PressAsync("ArrowDown");
                Assert.Equal("complete", await GetFocusedTaskMenuActionAsync(page));

                await page.Keyboard.PressAsync("ArrowUp");
                Assert.Equal("trash", await GetFocusedTaskMenuActionAsync(page));

                await page.Keyboard.PressAsync("Home");
                Assert.Equal("complete", await GetFocusedTaskMenuActionAsync(page));

                // Escape closes menu and restores focus to the exact .task-row-more button that opened it.
                await page.Keyboard.PressAsync("Escape");
                Assert.True(await page.Locator("#task-action-menu").IsHiddenAsync());
                Assert.Equal("false", await secondMoreButton.GetAttributeAsync("aria-expanded"));
                Assert.True(await secondMoreButton.EvaluateAsync<bool>("el => document.activeElement === el"));

                // Clicking the same ... button twice toggles the menu open and closed.
                await secondMoreButton.ClickAsync();
                Assert.False(await page.Locator("#task-action-menu").IsHiddenAsync());
                await secondMoreButton.ClickAsync();
                Assert.True(await page.Locator("#task-action-menu").IsHiddenAsync());

                // Pressing F4 while secondTitle's menu is open stars secondTitle (not firstTitle).
                await secondMoreButton.ClickAsync();
                await page.Keyboard.PressAsync("F4");
                await WaitForAppIdleAsync(page);
                Assert.True(await page.Locator("#task-action-menu").IsHiddenAsync());
                Assert.Equal(
                    "true",
                    await TaskRowShell(page, secondTitle).Locator(".task-row-star-button").GetAttributeAsync("aria-pressed"));
                Assert.Equal(
                    "false",
                    await TaskRowShell(page, firstTitle).Locator(".task-row-star-button").GetAttributeAsync("aria-pressed"));

                // Pressing F6 while secondTitle's menu is open enters selection mode with secondTitle pre-selected;
                // pressing F6 again exits selection mode.
                await secondMoreButton.ClickAsync();
                await page.Keyboard.PressAsync("F6");
                Assert.True(await page.Locator("#task-action-menu").IsHiddenAsync());
                Assert.Equal("1 selected", await page.Locator("#task-list-header-count").TextContentAsync());
                Assert.True(await TaskRowShell(page, secondTitle).Locator(".task-row-select").IsCheckedAsync());
                Assert.False(await TaskRowShell(page, firstTitle).Locator(".task-row-select").IsCheckedAsync());
                // Check within the same event turn. A pending row focus can steal focus from the next F7 menu.
                Assert.True(await page.EvaluateAsync<bool>(
                    """
                    () => {
                      document.activeElement.dispatchEvent(new KeyboardEvent('keydown', {
                        key: 'F6', bubbles: true, cancelable: true
                      }))
                      return document.activeElement.matches('#task-list .task-row.is-selected')
                    }
                    """), "F6 should return focus to the current task before the next shortcut.");
                Assert.True(await page.Locator("#task-selection-bar").IsHiddenAsync());

                var search = page.Locator("#task-search");
                await search.FillAsync(secondTitle);
                await page.Keyboard.PressAsync("F6");
                Assert.True(await page.Locator("#task-selection-bar").IsVisibleAsync());
                await page.Keyboard.PressAsync("F6");
                Assert.Equal("task-select-mode-button", await page.EvaluateAsync<string>("document.activeElement.id"));
                await search.FillAsync("");

                // Pressing F9 while secondTitle's menu is open completes secondTitle (not firstTitle),
                // stays in Active with firstTitle selected, and shows the Undo toast.
                await secondMoreButton.ClickAsync();
                await page.Keyboard.PressAsync("F9");
                await WaitForAppIdleAsync(page);

                Assert.Equal("Active", await page.Locator("#task-list-title").TextContentAsync());
                Assert.Equal(firstTitle, await page.Locator("#task-title").InputValueAsync());
                await page.Locator("#task-undo-toast:not([hidden])").WaitForAsync();
                Assert.Equal("Task completed", await page.Locator("#task-undo-message").TextContentAsync());
                Assert.Equal(1, await TaskRowShell(page, firstTitle).CountAsync());
                Assert.Equal(0, await TaskRowShell(page, secondTitle).CountAsync());

                await OpenTaskViewAsync(page, "completed", "Completed");
                Assert.Equal(1, await TaskRowShell(page, secondTitle).CountAsync());

                await OpenTaskViewAsync(page, "active", "Active");
                Assert.Equal(1, await TaskRowShell(page, firstTitle).CountAsync());
                Assert.Equal(0, await TaskRowShell(page, secondTitle).CountAsync());

                // Compact/stacked layout: #task-detail-context-menu-button exposes the same full menu + Escape focus return.
                await TaskRowShell(page, firstTitle).Locator(".task-row").ClickAsync();
                await WaitForAppIdleAsync(page);
                await page.SetViewportSizeAsync(820, 900);
                var detailMenuButton = page.Locator("#task-detail-context-menu-button");
                Assert.False(await detailMenuButton.IsHiddenAsync());

                await detailMenuButton.ClickAsync();
                Assert.Equal(
                    ["complete", "cancel", "toggle-star", "select", "trash"],
                    await GetVisibleTaskMenuActionsAsync(page));
                Assert.Equal(
                    "F9",
                    await page.Locator("#task-action-menu [data-task-action='complete'] kbd.task-action-shortcut").TextContentAsync());
                await page.Keyboard.PressAsync("Escape");
                Assert.True(await page.Locator("#task-action-menu").IsHiddenAsync());
                Assert.True(await detailMenuButton.EvaluateAsync<bool>("el => document.activeElement === el"));

                // Pressing F7 from #task-title opens the selected task's ... menu and Escape restores focus to #task-title.
                await page.Locator("#task-title").FocusAsync();
                await page.Keyboard.PressAsync("F7");
                Assert.False(await page.Locator("#task-action-menu").IsHiddenAsync());
                Assert.Equal("complete", await GetFocusedTaskMenuActionAsync(page));
                await page.Keyboard.PressAsync("Escape");
                Assert.True(await page.Locator("#task-action-menu").IsHiddenAsync());
                Assert.Equal("task-title", await page.EvaluateAsync<string>("() => document.activeElement?.id || ''"));

                // Shift+F10 on a focused task row also opens that task's ... menu.
                await page.SetViewportSizeAsync(1440, 900);
                var firstRow = TaskRowShell(page, firstTitle).Locator(".task-row");
                await firstRow.FocusAsync();
                await page.Keyboard.PressAsync("Shift+F10");
                Assert.False(await page.Locator("#task-action-menu").IsHiddenAsync());
                await page.Keyboard.PressAsync("F7");
                Assert.True(await page.Locator("#task-action-menu").IsHiddenAsync());
                Assert.True(await firstRow.EvaluateAsync<bool>("el => document.activeElement === el"));
            });
    }

    private static Task<string[]> GetVisibleTaskMenuActionsAsync(IPage page) =>
        page.EvaluateAsync<string[]>(
            """
            () => [...document.querySelectorAll('#task-action-menu .task-action-menu-item')]
              .filter(item => !item.hidden)
              .map(item => item.getAttribute('data-task-action') || '')
            """);

    private static Task<string> GetFocusedTaskMenuActionAsync(IPage page) =>
        page.EvaluateAsync<string>(
            "() => document.activeElement?.getAttribute('data-task-action') || ''");
}
