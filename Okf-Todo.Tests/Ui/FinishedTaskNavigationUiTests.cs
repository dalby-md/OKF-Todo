using Microsoft.Playwright;

namespace Okf_Todo.UiTests;

public sealed partial class NewTaskDialogUiTests
{
    [Fact]
    public async Task FinishedTaskNavigation_DefaultsToStayInViewWithUndoToastAndDismiss()
    {
        await RunWorkspaceTestAsync(
            "finished-task-stay-with-undo",
            width: 1440,
            height: 900,
            failOnConsoleErrors: true,
            test: async (page, _) =>
            {
                await HoldUndoTimerAsync(page);
                await DismissFirstRunPromptAsync(page);
                const string firstTitle = "Alpha active task";
                const string secondTitle = "Beta active task";
                await CreateTaskThroughDialogAsync(page, firstTitle);
                await CreateTaskThroughDialogAsync(page, secondTitle);

                // Complete via #complete-button: stays in Active, selects remaining task, shows Undo toast.
                await TaskRowShell(page, firstTitle).Locator(".task-row").ClickAsync();
                await WaitForAppIdleAsync(page);
                await page.Locator("#complete-button").ClickAsync();
                await WaitForAppIdleAsync(page);

                Assert.Equal("Active", await page.Locator("#task-list-title").TextContentAsync());
                Assert.Equal(0, await TaskRowShell(page, firstTitle).CountAsync());
                Assert.Equal(1, await TaskRowShell(page, secondTitle).CountAsync());
                Assert.Equal(secondTitle, await page.Locator("#task-title").InputValueAsync());
                await page.Locator("#task-undo-toast:not([hidden])").WaitForAsync();
                Assert.Equal("Task completed", await page.Locator("#task-undo-message").TextContentAsync());

                // Undo reopens firstTitle back into Active, hides toast, and selects it as editable.
                await page.Locator("#task-undo-button").ClickAsync();
                await WaitForAppIdleAsync(page);

                Assert.True(await page.Locator("#task-undo-toast").IsHiddenAsync());
                Assert.Equal("Active", await page.Locator("#task-list-title").TextContentAsync());
                Assert.Equal(1, await TaskRowShell(page, firstTitle).CountAsync());
                Assert.Equal(firstTitle, await page.Locator("#task-title").InputValueAsync());
                Assert.Equal("Complete", await page.Locator("#complete-button").TextContentAsync());
                Assert.Equal("Task reopened", await page.Locator("#save-status").TextContentAsync());

                // Cancel via #cancel-button: stays in Active, shows "Task cancelled" Undo toast, Undo restores.
                await page.Locator("#cancel-button").ClickAsync();
                await WaitForAppIdleAsync(page);

                Assert.Equal("Active", await page.Locator("#task-list-title").TextContentAsync());
                Assert.Equal(0, await TaskRowShell(page, firstTitle).CountAsync());
                Assert.Equal(secondTitle, await page.Locator("#task-title").InputValueAsync());
                await page.Locator("#task-undo-toast:not([hidden])").WaitForAsync();
                Assert.Equal("Task cancelled", await page.Locator("#task-undo-message").TextContentAsync());

                await page.Locator("#task-undo-button").ClickAsync();
                await WaitForAppIdleAsync(page);

                Assert.True(await page.Locator("#task-undo-toast").IsHiddenAsync());
                Assert.Equal(1, await TaskRowShell(page, firstTitle).CountAsync());
                Assert.Equal(firstTitle, await page.Locator("#task-title").InputValueAsync());
                Assert.Equal("Task reopened", await page.Locator("#save-status").TextContentAsync());

                // Complete via F9 then dismiss toast with × -> toast hides and task stays completed.
                await page.Keyboard.PressAsync("F9");
                await WaitForAppIdleAsync(page);
                await page.Locator("#task-undo-toast:not([hidden])").WaitForAsync();
                await page.Locator("#task-undo-dismiss").ClickAsync();
                Assert.True(await page.Locator("#task-undo-toast").IsHiddenAsync());
                Assert.Equal(0, await TaskRowShell(page, firstTitle).CountAsync());

                // Completing the last active task renders empty details cleanly while keeping the Undo toast visible.
                await page.Locator("#complete-button").ClickAsync();
                await WaitForAppIdleAsync(page);
                Assert.Equal("Active", await page.Locator("#task-list-title").TextContentAsync());
                Assert.True(await page.Locator("#task-empty-details").IsVisibleAsync());
                await page.Locator("#task-undo-toast:not([hidden])").WaitForAsync();
                Assert.Equal("Task completed", await page.Locator("#task-undo-message").TextContentAsync());

                await page.Locator("#task-undo-button").ClickAsync();
                await WaitForAppIdleAsync(page);
                Assert.Equal(secondTitle, await page.Locator("#task-title").InputValueAsync());
                Assert.Equal(1, await TaskRowShell(page, secondTitle).CountAsync());
            });
    }

    [Fact]
    public async Task FinishedTaskNavigation_UndoRestoresClearedWaitingTargetOnCompleteAndCancel()
    {
        await RunWorkspaceTestAsync(
            "finished-task-undo-waiting",
            width: 1440,
            height: 900,
            failOnConsoleErrors: true,
            test: async (page, fixture) =>
            {
                await HoldUndoTimerAsync(page);
                await DismissFirstRunPromptAsync(page);
                const string title = "Blocked vendor patch";
                await CreateTaskThroughDialogAsync(page, title);
                var taskId = int.Parse((await TaskRowShell(page, title).GetAttributeAsync("data-task-id"))!);
                await fixture.SendBridgeAsync("task.waiting.add", new { taskId, label = "Vendor patch" });

                await OpenTaskViewAsync(page, "waiting", "Waiting");
                await TaskRowShell(page, title).Locator(".task-row").ClickAsync();
                await WaitForAppIdleAsync(page);
                Assert.Equal("Vendor patch", await page.Locator("#waiting-text").InputValueAsync());

                // Complete waiting task via confirmation dialog, then Undo -> task returns to Waiting with target restored.
                await page.Locator("#complete-button").ClickAsync();
                await page.Locator("#complete-wait-overlay:not([hidden])").WaitForAsync();
                Assert.Equal("Vendor patch", await page.Locator("#complete-wait-target").TextContentAsync());
                await page.Locator("#complete-wait-clear-button").ClickAsync();
                await WaitForAppIdleAsync(page);

                Assert.Equal("Waiting", await page.Locator("#task-list-title").TextContentAsync());
                Assert.Equal(0, await TaskRowShell(page, title).CountAsync());
                await page.Locator("#task-undo-toast:not([hidden])").WaitForAsync();
                Assert.Equal("Task completed", await page.Locator("#task-undo-message").TextContentAsync());

                await page.Locator("#task-undo-button").ClickAsync();
                await WaitForAppIdleAsync(page);

                Assert.Equal("Waiting", await page.Locator("#task-list-title").TextContentAsync());
                Assert.Equal(1, await TaskRowShell(page, title).CountAsync());
                Assert.Equal("Vendor patch", await page.Locator("#waiting-text").InputValueAsync());

                // Cancel waiting task, then Undo -> task returns to Waiting with target restored.
                await page.Locator("#cancel-button").ClickAsync();
                await WaitForAppIdleAsync(page);

                Assert.Equal("Waiting", await page.Locator("#task-list-title").TextContentAsync());
                Assert.Equal(0, await TaskRowShell(page, title).CountAsync());
                await page.Locator("#task-undo-toast:not([hidden])").WaitForAsync();
                Assert.Equal("Task cancelled", await page.Locator("#task-undo-message").TextContentAsync());

                await page.Locator("#task-undo-button").ClickAsync();
                await WaitForAppIdleAsync(page);

                Assert.Equal("Waiting", await page.Locator("#task-list-title").TextContentAsync());
                Assert.Equal(1, await TaskRowShell(page, title).CountAsync());
                Assert.Equal("Vendor patch", await page.Locator("#waiting-text").InputValueAsync());
            });
    }

    [Fact]
    public async Task FinishedTaskNavigation_UnselectedRowMenuKeepsDirtyCurrentTaskUntouched()
    {
        await RunWorkspaceTestAsync(
            "finished-task-unselected-dirty",
            width: 1440,
            height: 900,
            failOnConsoleErrors: true,
            test: async (page, _) =>
            {
                await HoldUndoTimerAsync(page);
                await DismissFirstRunPromptAsync(page);
                const string openTitle = "Open task with unsaved edits";
                const string otherTitle = "Unselected task to finish";
                await CreateTaskThroughDialogAsync(page, openTitle);
                await CreateTaskThroughDialogAsync(page, otherTitle);

                await TaskRowShell(page, openTitle).Locator(".task-row").ClickAsync();
                await WaitForAppIdleAsync(page);

                const string editedTitle = "Open task with unsaved edits (draft)";
                await page.Locator("#task-title").FillAsync(editedTitle);
                Assert.Equal("Unsaved changes", await page.Locator("#save-status").TextContentAsync());

                // Complete unselected row from its ... menu: no unsaved dialog, open task remains dirty.
                await TaskRowShell(page, otherTitle).Locator(".task-row-more").ClickAsync();
                await page.Locator("#task-action-menu [data-task-action='complete']").ClickAsync();
                await WaitForAppIdleAsync(page);

                Assert.True(await page.Locator("#unsaved-changes-overlay").IsHiddenAsync());
                Assert.Equal("Active", await page.Locator("#task-list-title").TextContentAsync());
                Assert.Equal(editedTitle, await page.Locator("#task-title").InputValueAsync());
                Assert.Equal("Unsaved changes", await page.Locator("#save-status").TextContentAsync());
                Assert.Equal(0, await TaskRowShell(page, otherTitle).CountAsync());
                await page.Locator("#task-undo-toast:not([hidden])").WaitForAsync();
                Assert.Equal("Task completed", await page.Locator("#task-undo-message").TextContentAsync());

                // Undo restores otherTitle without discarding openTitle's unsaved edits.
                await page.Locator("#task-undo-button").ClickAsync();
                await WaitForAppIdleAsync(page);

                Assert.Equal(1, await TaskRowShell(page, otherTitle).CountAsync());
                Assert.Equal(editedTitle, await page.Locator("#task-title").InputValueAsync());
                Assert.Equal("Unsaved changes", await page.Locator("#save-status").TextContentAsync());

                // Cancel unselected row from its ... menu behaves the same way.
                await TaskRowShell(page, otherTitle).Locator(".task-row-more").ClickAsync();
                await page.Locator("#task-action-menu [data-task-action='cancel']").ClickAsync();
                await WaitForAppIdleAsync(page);

                Assert.True(await page.Locator("#unsaved-changes-overlay").IsHiddenAsync());
                Assert.Equal(editedTitle, await page.Locator("#task-title").InputValueAsync());
                Assert.Equal("Unsaved changes", await page.Locator("#save-status").TextContentAsync());
                Assert.Equal(0, await TaskRowShell(page, otherTitle).CountAsync());
                Assert.Equal("Task cancelled", await page.Locator("#task-undo-message").TextContentAsync());

                await page.Locator("#task-undo-button").ClickAsync();
                await WaitForAppIdleAsync(page);
                Assert.Equal(1, await TaskRowShell(page, otherTitle).CountAsync());
                Assert.Equal(editedTitle, await page.Locator("#task-title").InputValueAsync());
                Assert.Equal("Unsaved changes", await page.Locator("#save-status").TextContentAsync());
            });
    }

    [Fact]
    public async Task FinishedTaskNavigation_MixedAllViewUpdatesInPlaceAndSupportsUndo()
    {
        await RunWorkspaceTestAsync(
            "finished-task-all-view",
            width: 1440,
            height: 900,
            failOnConsoleErrors: true,
            test: async (page, _) =>
            {
                await HoldUndoTimerAsync(page);
                await DismissFirstRunPromptAsync(page);
                const string title = "All view mixed lifecycle task";
                await CreateTaskThroughDialogAsync(page, title);

                await OpenTaskViewAsync(page, "all", "All");
                await TaskRowShell(page, title).Locator(".task-row").ClickAsync();
                await WaitForAppIdleAsync(page);

                // Complete in All view: stays in All, task stays selected in read-only mode, Undo toast appears.
                await page.Locator("#complete-button").ClickAsync();
                await WaitForAppIdleAsync(page);

                Assert.Equal("All", await page.Locator("#task-list-title").TextContentAsync());
                Assert.Equal(title, await page.Locator("#task-title").InputValueAsync());
                Assert.Equal("Reopen", await page.Locator("#complete-button").TextContentAsync());
                await AssertCurrentTaskReadOnlyAsync(page, "Completed task — read only");
                await page.Locator("#task-undo-toast:not([hidden])").WaitForAsync();
                Assert.Equal("Task completed", await page.Locator("#task-undo-message").TextContentAsync());

                // Undo reopens in place back to editable ACTIVE.
                await page.Locator("#task-undo-button").ClickAsync();
                await WaitForAppIdleAsync(page);

                Assert.Equal("All", await page.Locator("#task-list-title").TextContentAsync());
                Assert.Equal(title, await page.Locator("#task-title").InputValueAsync());
                Assert.Equal("Complete", await page.Locator("#complete-button").TextContentAsync());
                await AssertCurrentTaskEditableAsync(page);
                Assert.Equal("Task reopened", await page.Locator("#save-status").TextContentAsync());
            });
    }

    [Fact]
    public async Task FinishedTaskNavigation_SwitchToViewPreferencePersistsAcrossReload()
    {
        await RunWorkspaceTestAsync(
            "finished-task-switch-preference",
            installClock: true,
            width: 1440,
            height: 900,
            failOnConsoleErrors: true,
            test: async (page, _) =>
            {
                await DismissFirstRunPromptAsync(page);
                const string title = "Switch preference task";
                await CreateTaskThroughDialogAsync(page, title);

                await page.Locator("#settings-button").ClickAsync();
                Assert.Equal("General", await page.Locator("#preferences-panel-title").TextContentAsync());
                var stayChoice = page.Locator("[data-preference-select='finished-task-navigation'] [data-value='STAY_WITH_UNDO']");
                var switchChoice = page.Locator("[data-preference-select='finished-task-navigation'] [data-value='SWITCH_TO_VIEW']");
                Assert.Equal("true", await stayChoice.GetAttributeAsync("aria-pressed"));
                Assert.Equal("false", await switchChoice.GetAttributeAsync("aria-pressed"));

                await switchChoice.ClickAsync();
                await AssertStatusAsync(page, "Finishing preference saved");
                Assert.Equal("true", await switchChoice.GetAttributeAsync("aria-pressed"));
                await page.Locator("#settings-close-button").ClickAsync();

                // Reload and verify preference persisted.
                await page.ReloadAsync(new PageReloadOptions { WaitUntil = WaitUntilState.DOMContentLoaded });
                await WaitForAppStartedAsync(page);

                await page.Locator("#settings-button").ClickAsync();
                Assert.Equal("true", await switchChoice.GetAttributeAsync("aria-pressed"));
                await page.Locator("#settings-close-button").ClickAsync();

                // Complete switches to Completed view with transition reveal and no Undo toast.
                await TaskRowShell(page, title).Locator(".task-row").ClickAsync();
                await WaitForAppIdleAsync(page);
                var reveal = TaskRowShell(page, title).Locator(".task-row.is-transition-reveal").WaitForAsync();
                await page.Locator("#complete-button").ClickAsync();
                await reveal;
                await WaitForAppIdleAsync(page);
                await page.Clock.FastForwardAsync(5_000);

                Assert.Equal("Completed", await page.Locator("#task-list-title").TextContentAsync());
                Assert.Equal(title, await page.Locator("#task-title").InputValueAsync());
                Assert.Equal("Reopen", await page.Locator("#complete-button").TextContentAsync());
                Assert.True(await page.Locator("#task-undo-toast").IsHiddenAsync());
                Assert.False(await TaskRowShell(page, title).Locator(".task-row").EvaluateAsync<bool>(
                    "el => el.classList.contains('is-transition-reveal')"));

                // Reopen returns to Active; Cancel switches to All view.
                await page.Locator("#complete-button").ClickAsync();
                await WaitForAppIdleAsync(page);
                Assert.Equal("Active", await page.Locator("#task-list-title").TextContentAsync());

                await page.Locator("#cancel-button").ClickAsync();
                await WaitForAppIdleAsync(page);
                Assert.Equal("All", await page.Locator("#task-list-title").TextContentAsync());
                Assert.Equal(title, await page.Locator("#task-title").InputValueAsync());
                Assert.True(await page.Locator("#task-undo-toast").IsHiddenAsync());
            });
    }
}
