using Microsoft.Playwright;

namespace Okf_Todo.UiTests;

// Helpers shared by the focused workspace UI tests.
public sealed partial class NewTaskDialogUiTests
{
    /// <summary>
    /// Starts a fresh app and browser, opens the workspace and waits until lookups are loaded.
    /// Each test gets its own browser: a long-running shared Edge process made keyboard focus
    /// checks unreliable after many tests.
    /// <paramref name="prepare"/> runs against the app before the page opens, for state the
    /// test needs but does not exercise. With <paramref name="failOnConsoleErrors"/> (enabled by
    /// default), any console error, uncaught page exception, or HTTP 4xx/5xx response from the
    /// local app server fails the test.
    /// </summary>
    private static async Task RunWorkspaceTestAsync(
        string pageVersion,
        Func<IPage, UiAppFixture, Task> test,
        bool seedSampleTasks = false,
        int width = 1487,
        int height = 1058,
        Func<UiAppFixture, Task>? prepare = null,
        bool failOnConsoleErrors = true)
    {
        await using var fixture = await UiAppFixture.CreateAsync(seedSampleTasks);
        if (prepare is not null)
        {
            await prepare(fixture);
        }

        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync(CreateHeadlessBrowserLaunchOptions());
        await using var context = await browser.NewContextAsync(new BrowserNewContextOptions
        {
            ViewportSize = new ViewportSize { Width = width, Height = height }
        });
        await context.AddInitScriptAsync(BridgeAdapterScript);

        var page = await context.NewPageAsync();
        var browserErrors = new List<string>();
        page.Console += (_, message) =>
        {
            if (message.Type == "error")
            {
                lock (browserErrors)
                {
                    browserErrors.Add($"console.error: {message.Text}");
                }
            }
        };
        page.PageError += (_, error) =>
        {
            lock (browserErrors)
            {
                browserErrors.Add($"pageerror: {error}");
            }
        };
        page.Response += (_, response) =>
        {
            if (response.Status >= 400
                && response.Url.StartsWith(fixture.BaseUrl, StringComparison.OrdinalIgnoreCase))
            {
                lock (browserErrors)
                {
                    browserErrors.Add($"HTTP {response.Status}: {response.Url}");
                }
            }
        };
        await page.GotoAsync(
            $"{fixture.BaseUrl}/index.html?v={pageVersion}",
            new PageGotoOptions { WaitUntil = WaitUntilState.DOMContentLoaded });
        await WaitForAppStartedAsync(page);
        await test(page, fixture);

        if (failOnConsoleErrors)
        {
            lock (browserErrors)
            {
                Assert.True(
                    browserErrors.Count == 0,
                    string.Join(Environment.NewLine, browserErrors));
            }
        }
    }

    /// <summary>
    /// Waits until the app is idle: no bridge request, task load, list reload, save or lifecycle
    /// action is in flight. Call it after each action whose result the test depends on.
    /// The app starts the work synchronously when a click or key press arrives, so the signal
    /// cannot report the state from before the action.
    /// </summary>
    private static Task WaitForAppIdleAsync(IPage page) =>
        page.WaitForFunctionAsync("() => document.body.hasAttribute('data-app-idle')");

    /// <summary>
    /// Waits until a freshly opened page has finished starting: lookups, lists, tasks and the
    /// first task are loaded.
    /// </summary>
    private static async Task WaitForAppStartedAsync(IPage page)
    {
        await WaitForAppIdleAsync(page);
        Assert.True(
            await page.Locator("#task-type option").CountAsync() > 0,
            "Expected the task lookups to be loaded after startup.");
    }

    /// <summary>
    /// Creates a task through the New task dialog and waits until creation has finished.
    /// The dialog closes before the app reloads the task list, so the dialog alone is not enough.
    /// </summary>
    private static async Task CreateTaskThroughDialogAsync(IPage page, string title)
    {
        await page.Locator("#new-task-button").ClickAsync();
        await page.Locator("#new-task-title-input").FillAsync(title);
        await page.Locator("#new-task-save-button").ClickAsync();
        // A failed save leaves the dialog open for correction. Waiting for it to close
        // would hide the actual failure behind a Playwright timeout.
        await WaitForAppIdleAsync(page);
        var status = await page.Locator("#save-status").TextContentAsync();
        if (await page.Locator("#new-task-overlay").IsVisibleAsync())
        {
            var validation = page.Locator("#new-task-error");
            var reason = await validation.IsVisibleAsync() ? await validation.TextContentAsync() : status;
            throw new InvalidOperationException($"New task dialog stayed open after Create task. {reason}");
        }

        Assert.Equal("Saved", status);
    }

    /// <summary>
    /// Opens a task view from the rail and waits until its list and first task have loaded.
    /// The heading changes immediately; the list and the editor follow.
    /// </summary>
    private static async Task OpenTaskViewAsync(IPage page, string view, string heading, bool dispatchClick = false)
    {
        var button = page.Locator($".task-view-rail-button[data-task-view='{view}']");
        if (dispatchClick)
        {
            await button.DispatchEventAsync("click");
        }
        else
        {
            await button.ClickAsync();
        }

        await WaitForAppIdleAsync(page);
        Assert.Equal(heading, await page.Locator("#task-list-title").TextContentAsync());
    }

    private static ILocator TaskRowShell(IPage page, string title) =>
        page.Locator(".task-row-shell").Filter(new LocatorFilterOptions { HasText = title });

    internal static string? GetHeadlessBrowserChannel(bool? isWindows = null) =>
        (isWindows ?? OperatingSystem.IsWindows()) ? "msedge" : null;

    internal static BrowserTypeLaunchOptions CreateHeadlessBrowserLaunchOptions(
        IEnumerable<string>? ignoreDefaultArgs = null) =>
        new()
        {
            Channel = GetHeadlessBrowserChannel(),
            Headless = true,
            IgnoreDefaultArgs = ignoreDefaultArgs
        };
}
