using Microsoft.Playwright;

namespace Okf_Todo.UiTests;

public sealed partial class NewTaskDialogUiTests
{
    [Fact]
    public async Task TaskSearch_RejectsInvalidNumbersAndReturnsToAnEmptyQueue()
    {
        await RunWorkspaceTestAsync("search-invalid", async (page, fixture) =>
        {
            await DismissFirstRunPromptAsync(page);
            var search = page.Locator("#task-search");
            foreach (var query in new[] { "#0", "#2147483648", "#99999999999999999999" })
            {
                await search.FillAsync(query);
                await search.PressAsync("Enter");
                await WaitForAppIdleAsync(page);
                Assert.Contains("valid task number", await page.Locator("#task-list").InnerTextAsync());
                Assert.Equal(query, await search.InputValueAsync());
                Assert.Equal("task-search", await page.EvaluateAsync<string>("document.activeElement.id"));
            }
            Assert.DoesNotContain("task.get", fixture.BridgeMessageTypes);
            await page.Keyboard.PressAsync("Escape");
            await page.WaitForFunctionAsync("() => document.activeElement.id === 'task-list'");
            Assert.Empty(await search.InputValueAsync());
            Assert.Empty(await page.Locator("#task-list .task-row").AllAsync());
        });
    }

    [Fact]
    public async Task TaskSearch_NumberUsesExactIdAndPreservesCompatibleFilters()
    {
        await RunWorkspaceTestAsync("search-local-number", async (page, fixture) =>
        {
            await DismissFirstRunPromptAsync(page);
            await CreateTaskThroughDialogAsync(page, "Original");
            var id = (await fixture.ReadTaskEvidenceAsync("Original")).TaskId;
            var reference = $"See #{id} for details";
            await CreateTaskThroughDialogAsync(page, reference);
            await page.Locator("#task-filter-button").ClickAsync();
            await page.Locator("#task-status-filter").SelectOptionAsync("ACTIVE");
            await page.Locator("#task-filter-button").ClickAsync();
            var search = page.Locator("#task-search");
            await search.FillAsync($"#{id} for");
            await search.PressAsync("Enter");
            await WaitForFocusedTaskAsync(page, reference);
            await search.FillAsync($"  #{id}  ");
            Assert.Equal("Original", await page.Locator("#task-list .task-row-title").InnerTextAsync());
            await search.PressAsync("ArrowDown");
            await WaitForFocusedTaskAsync(page, "Original");
            Assert.Equal($"  #{id}  ", await search.InputValueAsync());
            await page.Keyboard.PressAsync("Escape");
            await WaitForFocusedTaskAsync(page, "Original");
            await TaskRowShell(page, reference).Locator(".task-row").ClickAsync();
            await WaitForFocusedTaskAsync(page, reference);
            await search.FillAsync($"#{id}");
            await search.PressAsync("Enter");
            await WaitForFocusedTaskAsync(page, "Original");
            Assert.Empty(await search.InputValueAsync());
            Assert.Equal("ACTIVE", await page.Locator("#task-status-filter").InputValueAsync());
        });
    }

    [Theory]
    [InlineData("Enter")]
    [InlineData("ArrowDown")]
    public async Task TaskSearch_OpensFirstMatchAndReturnsFocusToTheQueue(string key)
    {
        await RunWorkspaceTestAsync($"search-{key}", async (page, _) =>
        {
            await DismissFirstRunPromptAsync(page);
            await CreateTaskThroughDialogAsync(page, "Invoice one");
            await CreateTaskThroughDialogAsync(page, "Invoice two");
            await CreateTaskThroughDialogAsync(page, "Unrelated");

            await page.Locator(".task-row.is-selected").FocusAsync();
            await page.Keyboard.PressAsync("i");
            var search = page.Locator("#task-search");
            Assert.True(await search.EvaluateAsync<bool>("el => el === document.activeElement"));
            await page.Keyboard.TypeAsync("nvoice");
            var matches = await page.Locator(".task-row-title").AllTextContentsAsync();
            Assert.Equal(2, matches.Count);
            await page.Keyboard.PressAsync(key);
            await WaitForFocusedTaskAsync(page, matches[0].Trim());
            Assert.Equal("invoice", await search.InputValueAsync());
            await page.Keyboard.PressAsync("ArrowDown");
            await WaitForFocusedTaskAsync(page, matches[1].Trim());

            await page.Keyboard.PressAsync("F3");
            await page.Keyboard.TypeAsync("missing");
            await page.Keyboard.PressAsync(key);
            Assert.Equal("missing", await search.InputValueAsync());
            Assert.True(await search.EvaluateAsync<bool>("el => el === document.activeElement"));
            Assert.Equal(matches[1].Trim(), await page.Locator("#task-title").InputValueAsync());
        });
    }

    [Fact]
    public async Task TaskSearch_ArrowUpFromFirstRowReturnsToSearchWithTheQuerySelected()
    {
        await RunWorkspaceTestAsync("search-arrow-up", async (page, _) =>
        {
            await DismissFirstRunPromptAsync(page);
            await CreateTaskThroughDialogAsync(page, "Invoice one");
            await CreateTaskThroughDialogAsync(page, "Invoice two");
            var search = page.Locator("#task-search");
            await search.FillAsync("invoice");
            var titles = await page.Locator(".task-row-title").AllTextContentsAsync();
            await search.PressAsync("ArrowDown");
            await WaitForFocusedTaskAsync(page, titles[0]);
            await page.Keyboard.PressAsync("ArrowDown");
            await WaitForFocusedTaskAsync(page, titles[1]);
            await page.Keyboard.PressAsync("ArrowUp");
            await WaitForFocusedTaskAsync(page, titles[0]);

            await page.Keyboard.PressAsync("ArrowUp");
            Assert.True(await search.EvaluateAsync<bool>("el => el === document.activeElement"));
            Assert.Equal("invoice", await search.InputValueAsync());
            Assert.Equal(titles[0], await page.Locator("#task-title").InputValueAsync());
            await page.Keyboard.TypeAsync("one");
            Assert.Equal("one", await search.InputValueAsync());
            await page.Keyboard.PressAsync("ArrowDown");
            await WaitForFocusedTaskAsync(page, "Invoice one");
            await page.Keyboard.PressAsync("Escape");
            await WaitForFocusedTaskAsync(page, "Invoice one");
            await page.Keyboard.PressAsync("Home");
            await WaitForFocusedTaskAsync(page, titles[0]);
            await page.Keyboard.PressAsync("ArrowUp");
            Assert.True(await search.EvaluateAsync<bool>("el => el === document.activeElement"));
            Assert.Empty(await search.InputValueAsync());
        });
    }

    [Fact]
    public async Task TaskSearch_EscapeRestoresTheFocusedRowFromResultsAndAnEmptySearchResult()
    {
        await RunWorkspaceTestAsync("search-escape", seedSampleTasks: true, test: async (page, _) =>
        {
            await page.Locator("#task-filter-button").ClickAsync();
            await page.Locator("#task-status-filter").SelectOptionAsync("ACTIVE");
            await page.Locator("#task-filter-button").ClickAsync();
            var titles = await page.Locator("#task-list .task-row-title").AllTextContentsAsync();
            var target = titles[^1].Trim();
            var search = page.Locator("#task-search");
            await search.FillAsync(target);
            await search.PressAsync("Enter");
            await WaitForFocusedTaskAsync(page, target);

            await page.Keyboard.PressAsync("F7");
            await page.Locator("#task-action-menu").WaitForAsync();
            await page.Keyboard.PressAsync("Escape");
            Assert.Equal(target, await search.InputValueAsync());
            await WaitForFocusedTaskAsync(page, target);

            await page.Keyboard.PressAsync("Escape");
            await WaitForFocusedTaskAsync(page, target);
            Assert.Empty(await search.InputValueAsync());
            Assert.Equal("ACTIVE", await page.Locator("#task-status-filter").InputValueAsync());
            Assert.Equal(titles.Count, await page.Locator("#task-list .task-row").CountAsync());
            await page.WaitForFunctionAsync(
                """
                () => {
                    const list = document.querySelector('#task-list')
                    const bounds = list.getBoundingClientRect()
                    const row = list.querySelector('.task-row.is-selected').getBoundingClientRect()
                    return list.scrollTop > 0 && row.top >= bounds.top - 1 && row.bottom <= bounds.bottom + 1
                }
                """);
            await page.Keyboard.PressAsync("ArrowUp");
            await WaitForFocusedTaskAsync(page, titles[^2].Trim());

            await page.Locator("#task-title").FillAsync("Unsaved title");
            await page.Keyboard.PressAsync("F3");
            await search.FillAsync("no match for this query");
            Assert.Empty(await page.Locator("#task-list .task-row").AllAsync());
            await page.Keyboard.PressAsync("Escape");
            await WaitForFocusedTaskAsync(page, "Unsaved title");
            Assert.Empty(await search.InputValueAsync());
            Assert.Equal(titles[^2].Trim(), await page.Locator(".task-row.is-selected .task-row-title").TextContentAsync());
        });
    }

    [Fact]
    public async Task TaskSearch_NumberJumpsAcrossListsAndViewsAfterUnsavedChangesCheck()
    {
        await RunWorkspaceTestAsync("search-number", prepare: CreateSupportListAsync, test: async (page, fixture) =>
        {
            await DismissFirstRunPromptAsync(page);
            await SelectAllListsScopeAsync(page);
            const string target = "Closed support ticket";
            await CreateTaskInListThroughDialogAsync(page, target, SupportListName);
            var id = (await fixture.ReadTaskEvidenceAsync(target)).TaskId;
            await fixture.SendBridgeAsync("task.complete", new { id });
            await page.Locator("#task-list-switcher").SelectOptionAsync(new SelectOptionValue { Label = "Default list" });
            await WaitForAppIdleAsync(page);
            await CreateTaskThroughDialogAsync(page, $"See #{id}");
            await page.Locator("#task-title").FillAsync("Unfinished draft");
            await page.Locator("#task-filter-button").ClickAsync();
            await page.Locator("#task-status-filter").SelectOptionAsync("ACTIVE");
            await page.Locator("#task-filter-button").ClickAsync();

            var search = page.Locator("#task-search");
            await page.Keyboard.PressAsync("F3");
            await page.Keyboard.TypeAsync("#999999");
            await page.Keyboard.PressAsync("Enter");
            await WaitForAppIdleAsync(page);
            Assert.Contains("not found", await page.Locator("#task-list").InnerTextAsync());
            Assert.True(await search.EvaluateAsync<bool>("el => el === document.activeElement"));
            Assert.True(await page.Locator("#unsaved-changes-overlay").IsHiddenAsync());

            await search.FillAsync($"#{id}");
            await search.PressAsync("ArrowDown");
            await WaitForAppIdleAsync(page);
            Assert.True(await search.EvaluateAsync<bool>("el => el === document.activeElement"));
            Assert.True(await page.Locator("#unsaved-changes-overlay").IsHiddenAsync());
            await search.PressAsync("Enter");
            await page.Locator("#unsaved-cancel-button").ClickAsync();
            await WaitForListScopeAndTaskAsync(page, "Default list", "Unfinished draft");
            Assert.Equal($"#{id}", await search.InputValueAsync());
            Assert.Equal("ACTIVE", await page.Locator("#task-status-filter").InputValueAsync());
            await search.PressAsync("Enter");
            await page.Locator("#unsaved-discard-button").ClickAsync();
            await WaitForFocusedTaskAsync(page, target);
            await WaitForListScopeAndTaskAsync(page, SupportListName, target);
            Assert.Equal("Completed", await page.Locator("#task-list-title").TextContentAsync());
            Assert.Empty(await search.InputValueAsync());
            Assert.Empty(await page.Locator("#task-status-filter").InputValueAsync());
        });
    }

    [Fact]
    public async Task TaskSearch_NumberKeepsCurrentEditsAndCanOpenTrashWithoutRestoring()
    {
        await RunWorkspaceTestAsync("search-number-trash", async (page, fixture) =>
        {
            await DismissFirstRunPromptAsync(page);
            await SelectAllListsScopeAsync(page);
            const string trashed = "Old invoice";
            await CreateTaskThroughDialogAsync(page, trashed);
            var oldId = (await fixture.ReadTaskEvidenceAsync(trashed)).TaskId;
            await fixture.SendBridgeAsync("task.trash", new { taskIds = new[] { oldId } });
            await CreateTaskThroughDialogAsync(page, "New invoice");
            var currentId = (await fixture.ReadTaskEvidenceAsync("New invoice")).TaskId;
            await page.Locator("#task-title").FillAsync("Changed invoice");

            var search = page.Locator("#task-search");
            await search.FillAsync($"#{currentId}");
            await search.PressAsync("Enter");
            await WaitForFocusedTaskAsync(page, "Changed invoice");
            Assert.Empty(await search.InputValueAsync());
            Assert.Equal("ALL", await page.Locator("#task-list-switcher").InputValueAsync());

            await page.Keyboard.PressAsync("#");
            await page.Keyboard.TypeAsync(oldId.ToString());
            await page.Keyboard.PressAsync("Enter");
            await page.Locator("#unsaved-save-button").ClickAsync();
            await WaitForFocusedTaskAsync(page, trashed);
            Assert.Equal("Trash", await page.Locator("#task-list-title").TextContentAsync());
            Assert.True(await page.Locator("#task-title").IsDisabledAsync());
            Assert.DoesNotContain("task.trash.restore", fixture.BridgeMessageTypes);
        });
    }

    private static async Task WaitForFocusedTaskAsync(IPage page, string title)
    {
        await page.WaitForFunctionAsync(
            "title => document.activeElement?.matches('.task-row.is-selected') && document.querySelector('#task-title').value === title",
            title);
        await WaitForAppIdleAsync(page);
    }
}
