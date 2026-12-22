using Microsoft.Playwright;

namespace Okf_Todo.UiTests;

public sealed partial class NewTaskDialogUiTests
{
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
            Assert.True(await page.Locator("#list-picker-overlay").IsHiddenAsync());
        });
    }

    private static Task WaitForEditorFocusAsync(IPage page) =>
        page.WaitForFunctionAsync("() => document.querySelector('#editor-host').contains(document.activeElement)");
}
