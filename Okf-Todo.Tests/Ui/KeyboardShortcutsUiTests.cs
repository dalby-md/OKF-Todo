using Microsoft.Playwright;

namespace Okf_Todo.UiTests;

public sealed partial class NewTaskDialogUiTests
{
    [Fact]
    public async Task KeyboardShortcuts_RetriesAnIncompleteGuideAndKeepsFocusInsideThePopup()
    {
        await RunWorkspaceTestAsync("shortcuts-retry", async (page, _) =>
        {
            await DismissFirstRunPromptAsync(page);
            await page.RouteAsync("**/help/using-okf-todo.md*", route =>
                route.FulfillAsync(new() { Body = "# Incomplete guide" }), new() { Times = 1 });
            var search = page.Locator("#task-search");
            await search.FillAsync("invoice");
            await search.PressAsync("Shift+F1");
            await page.Locator("#shortcuts-status").Filter(new() { HasText = "reopen" }).WaitForAsync();
            await page.Keyboard.PressAsync("Escape");
            Assert.Equal("task-search", await page.EvaluateAsync<string>("document.activeElement.id"));

            await page.Keyboard.PressAsync("Shift+F1");
            await page.WaitForFunctionAsync(
                "() => document.querySelector('#shortcuts-status').textContent !== 'Loading shortcuts…'");
            var groups = page.Locator("#shortcuts-groups section:visible");
            Assert.Contains("List navigation", await groups.Locator("h3").AllTextContentsAsync());
            await page.Keyboard.PressAsync("Shift+Tab");
            Assert.Equal("shortcuts-body", await page.EvaluateAsync<string>("document.activeElement.id"));
            await page.Keyboard.PressAsync("Tab");
            Assert.Equal("shortcuts-query", await page.EvaluateAsync<string>("document.activeElement.id"));
            await page.Keyboard.TypeAsync("LIST navigation");
            Assert.Single(await groups.AllAsync());
            Assert.Contains("Ctrl", await groups.InnerTextAsync());
            Assert.Contains("F5", await groups.InnerTextAsync());
            await page.Keyboard.PressAsync("F5");
            await page.Keyboard.PressAsync("Control+Tab");
            Assert.True(await page.Locator("#list-picker-overlay").IsHiddenAsync());
            await page.Keyboard.PressAsync("Escape");
            Assert.Equal("invoice", await search.InputValueAsync());
            Assert.Equal("task-search", await page.EvaluateAsync<string>("document.activeElement.id"));
        });
    }

    [Theory]
    [InlineData("HTML")]
    [InlineData("MARKDOWN")]
    public async Task KeyboardShortcuts_SearchesTheOfflineGuideAndReturnsToTheEditor(string format)
    {
        await RunWorkspaceTestAsync($"shortcuts-{format}", width: 1280, height: 800, prepare: fixture =>
            fixture.SendBridgeAsync("editor.preference.save", new
            {
                bodyFormatCode = format,
                markdownEditType = "MARKDOWN",
                editorHeight = 360
            }), test: async (page, _) =>
        {
            await DismissFirstRunPromptAsync(page);
            await CreateTaskThroughDialogAsync(page, "Keyboard test");
            await page.Locator("#task-title").FillAsync("Unsaved work");
            await FocusEditorAsync(page);
            await page.Keyboard.PressAsync("Shift+F1");
            var search = page.Locator("#shortcuts-query");
            await search.WaitForAsync();
            var rows = page.Locator("#shortcuts-groups tbody tr:visible");
            await rows.First.WaitForAsync();
            var total = await rows.CountAsync();
            Assert.Equal("shortcuts-query", await page.EvaluateAsync<string>("document.activeElement.id"));
            Assert.True(await page.Locator("#help-overlay").IsHiddenAsync());
            await CaptureViewportAsync(page, $"keyboard-shortcuts-{format}.png");

            var searchTop = await search.EvaluateAsync<double>("el => el.getBoundingClientRect().top");
            await page.Keyboard.TypeAsync("ctrl+tab");
            Assert.Equal(searchTop, await search.EvaluateAsync<double>("el => el.getBoundingClientRect().top"));
            Assert.Single(await rows.AllAsync());
            Assert.Contains("previous list", await rows.InnerTextAsync());
            await search.FillAsync("comment");
            Assert.Contains("Enter", await rows.InnerTextAsync());
            await search.FillAsync("down");
            Assert.Contains("↓", await rows.First.InnerTextAsync());
            await search.FillAsync("nothing matches this");
            Assert.Empty(await rows.AllAsync());
            Assert.True(await page.Locator("#shortcuts-status").IsVisibleAsync());
            await page.Keyboard.PressAsync("F2");
            Assert.True(await page.Locator("#new-task-overlay").IsHiddenAsync());
            await page.Keyboard.PressAsync("Escape");
            await WaitForEditorFocusAsync(page);
            Assert.Equal("Unsaved work", await page.Locator("#task-title").InputValueAsync());

            await OpenAppearancePreferencesAsync(page);
            await page.Locator("[data-preference-select='color-scheme'] [data-value='DARK']").ClickAsync();
            await WaitForAppIdleAsync(page);
            await WaitForDarkThemeAsync(page);
            await page.Locator("#settings-close-button").ClickAsync();
            await page.Locator("#shortcuts-button").ClickAsync();
            var dialog = page.Locator(".shortcuts-dialog");
            Assert.Equal("rgb(17, 25, 34)", await dialog.EvaluateAsync<string>("el => getComputedStyle(el).backgroundColor"));
            Assert.Equal("rgb(237, 243, 246)", await rows.First.Locator("td").First.EvaluateAsync<string>("el => getComputedStyle(el).color"));
            await CaptureViewportAsync(page, $"keyboard-shortcuts-desktop-dark-{format}.png");
            await page.SetViewportSizeAsync(620, 740);
            Assert.Empty(await search.InputValueAsync());
            Assert.Equal(total, await rows.CountAsync());
            Assert.True(await page.Locator("#shortcuts-body").EvaluateAsync<bool>("el => el.scrollWidth <= el.clientWidth"));
            await CaptureViewportAsync(page, $"keyboard-shortcuts-dark-{format}.png");
            await page.Locator("#shortcuts-close").ClickAsync();
            Assert.Equal("shortcuts-button", await page.EvaluateAsync<string>("document.activeElement.id"));
            await page.Keyboard.PressAsync("F1");
            await page.Locator("#help-content #hotkey-map").WaitForAsync();
            Assert.Equal(total, await page.Locator("#help-content").EvaluateAsync<int>(
                "() => window.jQuery('#hotkey-map').nextUntil('h2', 'table').find('tbody tr').length"));
        });
    }
}
