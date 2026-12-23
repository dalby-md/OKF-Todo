using Microsoft.Playwright;

namespace Okf_Todo.UiTests;

public sealed partial class NewTaskDialogUiTests
{
    [Fact]
    public async Task ListPicker_AutoSaveBlocksInvalidSwitchAndPersistsCorrectedDraft()
    {
        await RunWorkspaceTestAsync("list-autosave", prepare: CreateSupportListAsync, test: async (page, fixture) =>
        {
            await DismissFirstRunPromptAsync(page);
            await page.Locator("#settings-button").ClickAsync();
            await page.Locator("[data-preference-select='unsaved-changes-action'] [data-value='SAVE']").ClickAsync();
            await WaitForAppIdleAsync(page);
            await page.Locator("#settings-close-button").ClickAsync();
            await CreateTaskThroughDialogAsync(page, "Original draft");
            var original = await fixture.ReadTaskEvidenceAsync("Original draft");
            await page.Locator("#task-title").FillAsync("");
            await page.Keyboard.PressAsync("F5");
            var query = page.Locator("#list-picker-query");
            await query.FillAsync(SupportListName);
            await query.PressAsync("Enter");
            await WaitForAppIdleAsync(page);
            Assert.Equal("Title is required", await page.Locator("#save-status").TextContentAsync());
            Assert.Equal("Default list", await page.Locator("#task-list-switcher option:checked").TextContentAsync());
            Assert.Equal("task-title", await page.EvaluateAsync<string>("document.activeElement.id"));

            await page.Locator("#task-title").FillAsync("Corrected draft");
            await page.Keyboard.PressAsync("Control+Tab");
            await query.WaitForAsync();
            Assert.Empty(await page.Locator("#list-picker-options kbd").AllAsync());
            await query.FillAsync(SupportListName);
            await query.PressAsync("Enter");
            await WaitForAppIdleAsync(page);
            await page.WaitForFunctionAsync("() => document.activeElement.id === 'task-list'");
            Assert.True(await page.Locator("#unsaved-changes-overlay").IsHiddenAsync());
            Assert.Equal(original.TaskId, (await fixture.ReadTaskEvidenceAsync("Corrected draft")).TaskId);
            await page.Keyboard.PressAsync("Control+Tab");
            await WaitForFocusedTaskAsync(page, "Corrected draft");
        });
    }

    [Fact]
    public async Task ListPicker_DeletedPreviousListFallsBackToPicker()
    {
        await RunWorkspaceTestAsync("list-deleted", prepare: CreateSupportListAsync, test: async (page, _) =>
        {
            await DismissFirstRunPromptAsync(page);
            await CreateTaskThroughDialogAsync(page, "Keep selected");
            await page.Locator("#task-list-switcher").SelectOptionAsync(new SelectOptionValue { Label = SupportListName });
            await WaitForAppIdleAsync(page);
            await page.Keyboard.PressAsync("Control+Tab");
            await WaitForFocusedTaskAsync(page, "Keep selected");
            await page.Keyboard.PressAsync("F5");
            var options = page.Locator("#list-picker-options");
            Assert.Contains(SupportListName, await options.Locator("[role=option]:has(kbd)").InnerTextAsync());
            await page.Keyboard.PressAsync("Escape");
            await OpenTaskListManagerAsync(page);
            await TaskListManagerRow(page, SupportListName).Locator(".task-list-manager-select").ClickAsync();
            await page.Locator("#task-list-delete-button").ClickAsync();
            await page.Locator("#task-list-delete-confirm").ClickAsync();
            await WaitForAppIdleAsync(page);
            await page.Locator("#task-lists-close-button").ClickAsync();
            await page.Keyboard.PressAsync("Control+Tab");
            var query = page.Locator("#list-picker-query");
            await query.WaitForAsync();
            Assert.DoesNotContain(SupportListName, await options.InnerTextAsync());
            Assert.Empty(await options.Locator("kbd").AllAsync());
            Assert.Equal(await options.Locator("[aria-current=true]").GetAttributeAsync("id"),
                await query.GetAttributeAsync("aria-activedescendant"));
            await query.PressAsync("Enter");
            await WaitForFocusedTaskAsync(page, "Keep selected");
        });
    }

    [Theory]
    [InlineData("HTML")]
    [InlineData("MARKDOWN")]
    public async Task ListPicker_EditorShortcutsPreserveDraftAndToggleBetweenLists(string format)
    {
        await RunWorkspaceTestAsync($"list-picker-{format}", prepare: async fixture =>
        {
            await CreateSupportListAsync(fixture);
            await fixture.SendBridgeAsync("editor.preference.save", new
            {
                bodyFormatCode = format,
                markdownEditType = "MARKDOWN",
                editorHeight = 360
            });
        }, test: async (page, _) =>
        {
            await DismissFirstRunPromptAsync(page);
            await CreateTaskThroughDialogAsync(page, "Original task");
            var query = page.Locator("#list-picker-query");
            await FocusEditorAsync(page);
            await page.Keyboard.PressAsync("Control+Tab");
            await query.WaitForAsync();
            await page.Keyboard.TypeAsync("missing");
            Assert.True(await page.Locator("#list-picker-empty").IsVisibleAsync());
            await page.Keyboard.PressAsync("Enter");
            Assert.True(await query.IsVisibleAsync());
            await page.Keyboard.PressAsync("Escape");
            await WaitForEditorFocusAsync(page);

            await page.Keyboard.PressAsync("F5");
            await query.WaitForAsync();
            Assert.Empty(await query.InputValueAsync());
            await page.Keyboard.PressAsync("ArrowDown");
            var selected = page.Locator("#list-picker-options [aria-selected=true] .list-picker-name");
            Assert.Equal("Support", await selected.TextContentAsync());
            await page.Keyboard.PressAsync("ArrowUp");
            Assert.Equal("Default list", await selected.TextContentAsync());
            await page.Keyboard.TypeAsync("UPP");
            Assert.Equal("Support", await selected.TextContentAsync());
            await page.Keyboard.PressAsync("Enter");
            await WaitForAppIdleAsync(page);
            await page.WaitForFunctionAsync("() => document.activeElement?.id === 'task-list'");
            await CreateTaskThroughDialogAsync(page, "Support ticket");

            await page.Locator("#task-title").FillAsync("Unsaved ticket");
            await FocusEditorAsync(page);
            await page.Keyboard.PressAsync("Control+Tab");
            await page.Locator("#unsaved-cancel-button").ClickAsync();
            await WaitForListScopeAndTaskAsync(page, "Support", "Unsaved ticket");
            await page.Keyboard.PressAsync("F5");
            await query.FillAsync("default");
            await page.Keyboard.PressAsync("Enter");
            await page.Locator("#unsaved-save-button").ClickAsync();
            await WaitForFocusedTaskAsync(page, "Original task");
            await page.Keyboard.PressAsync("Control+Tab");
            await WaitForFocusedTaskAsync(page, "Unsaved ticket");
            await page.Keyboard.PressAsync("Control+Tab");
            await WaitForFocusedTaskAsync(page, "Original task");
        });
    }

    private static async Task<int> CreateStarredTaskAsync(UiAppFixture fixture, string title)
    {
        await fixture.SendBridgeAsync("task.create", new
        {
            title,
            taskTypeCode = "REQUEST",
            taskPriorityCode = "NORMAL",
            body = "",
            bodyFormatCode = "HTML"
        });
        var id = (await fixture.ReadTaskEvidenceAsync(title)).TaskId;
        await fixture.SendBridgeAsync("task.star.set", new { id, isStarred = true });
        return id;
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ListPicker_RestoresFinishedGroupAndFallsBackWhenRememberedTaskIsGone(bool keepActiveStar)
    {
        int finishedId = 0, activeId = 0;
        await RunWorkspaceTestAsync("list-finished", prepare: async fixture =>
        {
            finishedId = await CreateStarredTaskAsync(fixture, "Finished star");
            await fixture.SendBridgeAsync("task.complete", new { id = finishedId });
            activeId = await CreateStarredTaskAsync(fixture, "Active star");
        }, test: async (page, fixture) =>
        {
            Assert.Equal("Active star", await page.Locator("#task-title").InputValueAsync());
            await OpenTaskViewAsync(page, "starred", "Starred");
            var toggle = page.Locator("#starred-finished-toggle");
            Assert.Equal("false", await toggle.GetAttributeAsync("aria-expanded"));
            var search = page.Locator("#task-search");
            await search.FillAsync($"#{finishedId}");
            await search.PressAsync("ArrowDown");
            Assert.Equal("task-search", await page.EvaluateAsync<string>("document.activeElement.id"));
            await search.PressAsync("Enter");
            await WaitForFocusedTaskAsync(page, "Finished star");
            Assert.Equal("true", await toggle.GetAttributeAsync("aria-expanded"));
            await SelectAllListsScopeAsync(page);
            Assert.Equal("Active", await page.Locator("#task-list-title").TextContentAsync());
            await page.Keyboard.PressAsync("Control+Tab");
            await WaitForFocusedTaskAsync(page, "Finished star");
            Assert.Equal("Starred", await page.Locator("#task-list-title").TextContentAsync());
            Assert.Equal("true", await toggle.GetAttributeAsync("aria-expanded"));
            await page.Keyboard.PressAsync("Control+Tab");
            await WaitForFocusedTaskAsync(page, "Active star");
            await fixture.SendBridgeAsync("task.star.set", new { id = finishedId, isStarred = false });
            if (!keepActiveStar)
            {
                await fixture.SendBridgeAsync("task.star.set", new { id = activeId, isStarred = false });
            }

            await page.Keyboard.PressAsync("Control+Tab");
            await WaitForAppIdleAsync(page);
            Assert.Equal("Default list", await page.Locator("#task-list-switcher option:checked").TextContentAsync());
            Assert.Equal("Starred", await page.Locator("#task-list-title").TextContentAsync());
            Assert.True(await toggle.IsHiddenAsync());
            if (keepActiveStar)
            {
                await WaitForFocusedTaskAsync(page, "Active star");
            }
            else
            {
                Assert.Empty(await page.Locator("#task-list .task-row").AllAsync());
                Assert.True(await page.Locator("#task-form").IsHiddenAsync());
                Assert.Equal("task-list", await page.EvaluateAsync<string>("document.activeElement.id"));
            }
        });
    }

    [Fact]
    public async Task ListPicker_RestoresQueuePositionAndFiltersAcrossAllLists()
    {
        await RunWorkspaceTestAsync("list-positions", seedSampleTasks: true, height: 780, test: async (page, _) =>
        {
            await OpenTaskViewAsync(page, "all", "All");
            await page.Locator("#task-filter-button").ClickAsync();
            await page.Locator("#task-status-filter").SelectOptionAsync("ACTIVE");
            await page.Locator("#task-filter-button").ClickAsync();
            var search = page.Locator("#task-search");
            await search.FillAsync("e");
            var last = page.Locator("#task-list .task-row").Last;
            var title = await last.Locator(".task-row-title").InnerTextAsync();
            await last.ClickAsync();
            await WaitForFocusedTaskAsync(page, title);
            var queue = page.Locator("#task-list");
            var top = await queue.EvaluateAsync<double>("el => el.scrollTop");
            Assert.True(top > 0);

            await SelectAllListsScopeAsync(page);
            Assert.Empty(await search.InputValueAsync());
            Assert.Empty(await page.Locator("#task-status-filter").InputValueAsync());
            await search.FillAsync("deployment");
            await search.PressAsync("Enter");
            await WaitForAppIdleAsync(page);
            var otherTitle = await page.Locator("#task-title").InputValueAsync();
            await page.Keyboard.PressAsync("Control+Tab");
            await WaitForFocusedTaskAsync(page, title);
            Assert.Equal("All", await page.Locator("#task-list-title").TextContentAsync());
            Assert.Equal("ACTIVE", await page.Locator("#task-status-filter").InputValueAsync());
            Assert.Equal("e", await search.InputValueAsync());
            Assert.InRange(Math.Abs(await queue.EvaluateAsync<double>("el => el.scrollTop") - top), 0, 1);
            await page.Keyboard.PressAsync("F5");
            await page.Locator("#list-picker-query").WaitForAsync();
            await CaptureViewportAsync(page, "list-picker.png");
            await page.Locator("#list-picker-options [data-scope='ALL']").ClickAsync();
            await WaitForListScopeAndTaskAsync(page, "All lists", otherTitle);
            Assert.Equal("deployment", await search.InputValueAsync());

            await OpenAppearancePreferencesAsync(page);
            await page.Locator("[data-preference-select='color-scheme'] [data-value='DARK']").ClickAsync();
            await WaitForAppIdleAsync(page);
            await page.Locator("#settings-close-button").ClickAsync();
            await page.SetViewportSizeAsync(740, 800);
            await page.Locator("#list-picker-button").ClickAsync();
            await page.Locator("#list-picker-query").WaitForAsync();
            await AssertNoHorizontalPageOverflowAsync(page);
            await CaptureViewportAsync(page, "list-picker-dark.png");
            await page.Keyboard.PressAsync("Escape");
            await page.Locator("#task-view").SelectOptionAsync("trash");
            await WaitForAppIdleAsync(page);
            Assert.Equal("Trash", await page.Locator("#task-list-title").TextContentAsync());
            Assert.True(await page.Locator("#list-picker-button").IsDisabledAsync());
            await page.Keyboard.PressAsync("F5");
            await page.Keyboard.PressAsync("Control+Tab");
            await WaitForAppIdleAsync(page);
            Assert.True(await page.Locator("#list-picker-overlay").IsHiddenAsync());
            Assert.Equal("Trash", await page.Locator("#task-list-title").TextContentAsync());
        });
    }

    private static Task WaitForEditorFocusAsync(IPage page) =>
        page.WaitForFunctionAsync("() => document.querySelector('#editor-host').contains(document.activeElement)");
}
