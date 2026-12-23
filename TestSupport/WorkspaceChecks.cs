using Microsoft.Playwright;

namespace OkfTodo.TestSupport;

// Both suites observe only the visible app and its idle signal. A dialog waiting
// for correction counts as idle, so inspect its error instead of waiting for closure.
internal static class WorkspaceChecks
{
    // Hold only the Undo dismissal. Bridge timeouts also use 15 seconds and must keep running.
    // The test owns this page and navigation discards the wrapper.
    public static Task HoldUndoTimerAsync(IPage page) =>
        page.EvaluateAsync("""
            () => {
              const schedule = window.setTimeout.bind(window)
              window.setTimeout = (callback, delay, ...args) =>
                callback?.name === 'dismissTrashUndo' && delay === 15000
                  ? 0
                  : schedule(callback, delay, ...args)
            }
            """);

    public static string IsoDate(DateTime date) =>
        date.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

    // The browser fetches the initially disabled stylesheet separately from the bridge.
    public static Task WaitForDarkThemeAsync(IPage page) =>
        page.WaitForFunctionAsync("""
            () => {
              const link = document.getElementById('dark-theme-stylesheet')
              return document.documentElement.classList.contains('theme-dark')
                && !link?.disabled && link?.sheet?.cssRules?.length > 0
            }
            """);

    public static Task WaitForAppIdleAsync(IPage page) =>
        page.WaitForFunctionAsync("() => document.body?.hasAttribute('data-app-idle')");

    public static async Task AssertStatusAsync(IPage page, string expected)
    {
        await WaitForAppIdleAsync(page);
        var status = await page.Locator("#save-status").TextContentAsync();
        if (await page.Locator("#save-status.is-error").CountAsync() != 0)
        {
            throw new InvalidOperationException($"Expected '{expected}'. The app reported '{status}'.");
        }

        Assert.Equal(expected, status);
    }

    public static async Task AssertTaskCreatedAsync(IPage page)
    {
        await WaitForAppIdleAsync(page);
        await AssertDialogClosedAsync(page, "new-task", "New task");
        Assert.Equal("Saved", await page.Locator("#save-status").TextContentAsync());
    }

    public static async Task AssertColorsResetAsync(IPage page)
    {
        await WaitForAppIdleAsync(page);
        var status = await page.Locator("#lookup-reset-all-colors-status").TextContentAsync();
        if (status != "All standard colors restored.")
            throw new InvalidOperationException($"Reset all colors did not finish successfully. {status}");
        Assert.True(await page.Locator("#lookup-reset-all-colors-button").IsEnabledAsync());
    }

    public static async Task SaveLookupAsync(IPage page)
    {
        await page.Locator("#lookup-edit-save-button").ClickAsync();
        await WaitForAppIdleAsync(page);
        await AssertDialogClosedAsync(page, "lookup-edit", "Edit lookup");
        Assert.Equal("Lookup saved", await page.Locator("#save-status").TextContentAsync());
    }

    public static async Task AssertExportCompletedAsync(IPage page)
    {
        // The clipboard promise can outlive the bridge request. Cancel stays
        // disabled until the export succeeds, fails or is cancelled.
        await page.WaitForFunctionAsync("""
            () => document.body.hasAttribute('data-app-idle') &&
              (document.querySelector('#task-export-overlay').hidden ||
               !document.querySelector('#task-export-cancel-button').disabled)
            """);
        await AssertDialogClosedAsync(page, "task-export", "Export");
    }

    private static async Task AssertDialogClosedAsync(IPage page, string id, string name)
    {
        if (await page.Locator($"#{id}-overlay").IsVisibleAsync())
        {
            var error = page.Locator($"#{id}-error");
            var reason = await error.IsVisibleAsync()
                ? await error.TextContentAsync()
                : await page.Locator("#save-status").TextContentAsync();
            throw new InvalidOperationException($"{name} dialog stayed open. {reason}");
        }
    }
}
