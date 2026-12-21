using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Playwright;

namespace Okf_Todo.UiTests;

public sealed partial class NewTaskDialogUiTests
{
    [Fact]
    public async Task BlindSpot_AllLocalScriptsStylesheetsAndHelpCarryVersionQueriesAndServeFromBuiltOutput()
    {
        await using var fixture = await UiAppFixture.CreateAsync(seedSampleTasks: true);

        // Verify UiAppFixture serves the compiled bin/<Configuration>/net10.0/wwwroot output
        // (including copied wwwroot/help/*.md), not the raw git source directory.
        var normalizedWwwroot = Path.GetFullPath(fixture.WwwrootPath);
        Assert.Contains(
            $"{Path.DirectorySeparatorChar}Okf-Todo{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}",
            normalizedWwwroot,
            StringComparison.OrdinalIgnoreCase);
        Assert.True(File.Exists(Path.Combine(normalizedWwwroot, "help", "using-okf-todo.md")));
        Assert.True(File.Exists(Path.Combine(normalizedWwwroot, "help", "okf-layer.md")));
        Assert.True(File.Exists(Path.Combine(normalizedWwwroot, "help", "mcp-server.md")));

        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions
        {
            Channel = GetHeadlessBrowserChannel(),
            Headless = true
        });
        await using var context = await browser.NewContextAsync(new BrowserNewContextOptions
        {
            ViewportSize = new ViewportSize { Width = 1480, Height = 960 }
        });
        await context.AddInitScriptAsync(BridgeAdapterScript);

        var page = await context.NewPageAsync();
        var requestedUrls = new ConcurrentQueue<string>();
        var browserErrors = new ConcurrentQueue<string>();

        page.Request += (_, request) =>
        {
            if (request.Url.StartsWith(fixture.BaseUrl, StringComparison.OrdinalIgnoreCase))
            {
                requestedUrls.Enqueue(request.Url);
            }
        };
        page.Console += (_, message) =>
        {
            if (message.Type == "error")
            {
                browserErrors.Enqueue($"console.error: {message.Text}");
            }
        };
        page.PageError += (_, error) => browserErrors.Enqueue($"pageerror: {error}");
        page.Response += (_, response) =>
        {
            if (response.Status >= 400
                && response.Url.StartsWith(fixture.BaseUrl, StringComparison.OrdinalIgnoreCase))
            {
                browserErrors.Enqueue($"HTTP {response.Status}: {response.Url}");
            }
        };

        await page.GotoAsync(
            $"{fixture.BaseUrl}/index.html?v=asset-version-audit-1",
            new PageGotoOptions { WaitUntil = WaitUntilState.DOMContentLoaded });
        await WaitForAppStartedAsync(page);
        await page.Locator(".tox-tinymce").WaitForAsync();

        // Exercise Markdown editor (CodeMirror + TOAST UI) and all three offline Help topics.
        await page.Locator("#settings-button").ClickAsync();
        await page.Locator("[data-preference-select='editor-mode'] [data-value='MARKDOWN']").ClickAsync();
        await WaitForAppIdleAsync(page);
        await page.Locator("#settings-close-button").ClickAsync();
        await page.Locator("#editor-host .CodeMirror").First.WaitForAsync();

        await page.Locator("#help-button").ClickAsync();
        foreach (var topic in new[] { "using-okf-todo", "okf-layer", "mcp-server" })
        {
            await page.Locator($"[data-help-topic='{topic}']").ClickAsync();
            await page.Locator("#help-content .help-document h1").WaitForAsync();
        }
        await page.Locator("#help-close-button").ClickAsync();

        Assert.Empty(browserErrors);

        var versionedExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".js",
            ".css",
            ".md"
        };
        var unversionedAssets = new List<string>();
        foreach (var rawUrl in requestedUrls.Distinct(StringComparer.Ordinal))
        {
            var uri = new Uri(rawUrl);
            var extension = Path.GetExtension(uri.AbsolutePath);
            if (!versionedExtensions.Contains(extension))
            {
                continue;
            }

            var query = QueryHelpers.ParseQuery(uri.Query);
            if (!query.TryGetValue("v", out var versionValue) || string.IsNullOrWhiteSpace(versionValue))
            {
                unversionedAssets.Add(rawUrl);
            }
        }

        Assert.Empty(unversionedAssets);
    }

    [Fact]
    public async Task BlindSpot_PersistentBrowserCacheOnSamePortLoadsUpgradedAppAndEditorScripts()
    {
        var tempRoot = Path.Combine(Path.GetTempPath(), "Okf-Todo.UiTests.Cache", Guid.NewGuid().ToString("N"));
        var stagedWwwroot = Path.Combine(tempRoot, "wwwroot");
        var persistentProfileDir = Path.Combine(tempRoot, "edge-profile");
        Directory.CreateDirectory(stagedWwwroot);
        Directory.CreateDirectory(persistentProfileDir);

        try
        {
            CopyDirectoryRecursive(UiAppFixture.FindBuiltWwwroot(), stagedWwwroot);
            var originalAppJs = await File.ReadAllTextAsync(Path.Combine(stagedWwwroot, "js", "app.js"));
            var originalEditorJs = await File.ReadAllTextAsync(Path.Combine(stagedWwwroot, "js", "editor.js"));
            var originalPurifyJs = await File.ReadAllTextAsync(Path.Combine(stagedWwwroot, "js", "purify.min.js"));

            await File.WriteAllTextAsync(
                Path.Combine(stagedWwwroot, "js", "app.js"),
                originalAppJs + "\nwindow.__okfAppBuildMarker = '1.0.5-cached';\n");
            await File.WriteAllTextAsync(
                Path.Combine(stagedWwwroot, "js", "editor.js"),
                originalEditorJs + "\nwindow.__okfEditorBuildMarker = '1.0.5-cached';\n");
            await File.WriteAllTextAsync(
                Path.Combine(stagedWwwroot, "js", "purify.min.js"),
                originalPurifyJs + "\nwindow.__okfPurifyBuildMarker = '1.0.5-cached';\n");

            var fixedPort = ReserveLoopbackPort();
            await using var fixture = await UiAppFixture.CreateAsync(
                seedSampleTasks: false,
                customWwwrootPath: stagedWwwroot,
                port: fixedPort,
                staticCacheControlHeader: "public, max-age=31536000, immutable");

            using var playwright = await Playwright.CreateAsync();
            await using var context = await playwright.Chromium.LaunchPersistentContextAsync(
                persistentProfileDir,
                new BrowserTypeLaunchPersistentContextOptions
                {
                    Channel = GetHeadlessBrowserChannel(),
                    Headless = true,
                    ViewportSize = new ViewportSize { Width = 1440, Height = 900 }
                });
            await context.AddInitScriptAsync(BridgeAdapterScript);

            // Launch 1: populate the persistent disk cache on fixedPort with the "old" build.
            var firstPage = context.Pages.FirstOrDefault() ?? await context.NewPageAsync();
            await firstPage.GotoAsync(
                $"{fixture.BaseUrl}/index.html?v=1005",
                new PageGotoOptions { WaitUntil = WaitUntilState.DOMContentLoaded });
            await WaitForAppStartedAsync(firstPage);
            await firstPage.Locator("#first-run-skip-button").ClickAsync();
            Assert.Equal("1.0.5-cached", await firstPage.EvaluateAsync<string>("() => window.__okfAppBuildMarker"));
            Assert.Equal("1.0.5-cached", await firstPage.EvaluateAsync<string>("() => window.__okfEditorBuildMarker"));
            Assert.Equal("1.0.5-cached", await firstPage.EvaluateAsync<string>("() => window.__okfPurifyBuildMarker"));

            // Simulate an in-place application upgrade on disk served from the exact same port.
            await File.WriteAllTextAsync(
                Path.Combine(stagedWwwroot, "js", "app.js"),
                originalAppJs + "\nwindow.__okfAppBuildMarker = '1.0.6-upgraded';\n");
            await File.WriteAllTextAsync(
                Path.Combine(stagedWwwroot, "js", "editor.js"),
                originalEditorJs + "\nwindow.__okfEditorBuildMarker = '1.0.6-upgraded';\n");
            await File.WriteAllTextAsync(
                Path.Combine(stagedWwwroot, "js", "purify.min.js"),
                originalPurifyJs + "\nwindow.__okfPurifyBuildMarker = '1.0.6-upgraded';\n");

            // Launch 2: same persistent browser cache and same port, new startup timestamp (?v=1006).
            var upgradedPage = await context.NewPageAsync();
            await firstPage.CloseAsync();
            await upgradedPage.GotoAsync(
                $"{fixture.BaseUrl}/index.html?v=1006",
                new PageGotoOptions { WaitUntil = WaitUntilState.DOMContentLoaded });
            await WaitForAppStartedAsync(upgradedPage);
            await upgradedPage.Locator("#first-run-skip-button").ClickAsync();

            Assert.Equal("1.0.6-upgraded", await upgradedPage.EvaluateAsync<string>("() => window.__okfAppBuildMarker"));
            Assert.Equal("1.0.6-upgraded", await upgradedPage.EvaluateAsync<string>("() => window.__okfEditorBuildMarker"));
            Assert.Equal("1.0.6-upgraded", await upgradedPage.EvaluateAsync<string>("() => window.__okfPurifyBuildMarker"));

            // Verify TinyMCE initializes cleanly and switching tasks after real typing opens the warning dialog.
            await CreateTaskThroughDialogAsync(upgradedPage, "Cache target task");
            await CreateTaskThroughDialogAsync(upgradedPage, "Cache edited task");
            await upgradedPage.Locator(".tox-tinymce").WaitForAsync();
            var tinyBody = upgradedPage.FrameLocator(".tox-edit-area__iframe").Locator("body");
            await tinyBody.ClickAsync();
            await tinyBody.PressSequentiallyAsync("Edited after same-port upgrade");

            await upgradedPage.Locator("#task-list .task-row").Filter(new() { HasText = "Cache target task" }).ClickAsync();
            await upgradedPage.Locator("#unsaved-changes-overlay").WaitForAsync();
            await upgradedPage.Locator("#unsaved-save-button").ClickAsync();
            await WaitForAppIdleAsync(upgradedPage);

            Assert.Equal("Cache target task", await upgradedPage.Locator("#task-title").InputValueAsync());
            Assert.Contains("Edited after same-port upgrade", await fixture.ReadTaskBodyAsync("Cache edited task"));
        }
        finally
        {
            DeleteTempDirectoryWithRetry(tempRoot);
        }
    }

    [Fact]
    public async Task BlindSpot_RealUserInputAcrossHtmlMarkdownAndWysiwygTriggersUnsavedWarningDialog()
    {
        await RunWorkspaceTestAsync(
            "real-editor-input-blind-spot",
            async (page, fixture) =>
            {
                await page.Locator("#first-run-skip-button").ClickAsync();
                await CreateTaskThroughDialogAsync(page, "Anchor task");
                await CreateTaskThroughDialogAsync(page, "HTML live input task");
                await page.Locator(".tox-tinymce").WaitForAsync();

                // 1. TinyMCE HTML: toolbar button + real typing -> + New task triggers warning dialog.
                var tinyFrame = page.FrameLocator(".tox-edit-area__iframe");
                var tinyBody = tinyFrame.Locator("body");
                await tinyBody.ClickAsync();
                await page.Locator(".tox-tbtn[aria-label='Bold']").ClickAsync();
                await tinyBody.PressSequentiallyAsync("Bold live typing");
                Assert.Equal("Unsaved changes", await page.Locator("#save-status").TextContentAsync());

                await page.Locator("#new-task-button").ClickAsync();
                await page.Locator("#unsaved-changes-overlay").WaitForAsync();
                await page.Locator("#unsaved-cancel-button").ClickAsync();
                Assert.True(await page.Locator("#new-task-overlay").IsHiddenAsync());

                // View rail switch also triggers warning dialog; Save persists bold text and switches view.
                await page.Locator(".task-view-rail-button[data-task-view='ready']").ClickAsync();
                await page.Locator("#unsaved-changes-overlay").WaitForAsync();
                await page.Locator("#unsaved-save-button").ClickAsync();
                await WaitForAppIdleAsync(page);
                Assert.Contains("Bold live typing", await fixture.ReadTaskBodyAsync("HTML live input task"));

                // 2. TinyMCE HTML: DOM input event without keyup (simulating mouse paste / spellcheck replacement).
                await OpenTaskViewAsync(page, "active", "Active");
                await page.Locator("#task-list .task-row").Filter(new() { HasText = "HTML live input task" }).ClickAsync();
                await WaitForAppIdleAsync(page);
                await page.Locator(".tox-tinymce").WaitForAsync();
                await tinyBody.EvaluateAsync(
                    """
                    body => {
                      const paragraph = document.createElement('p')
                      paragraph.textContent = 'Pasted via input event without keyup'
                      body.appendChild(paragraph)
                      body.dispatchEvent(new InputEvent('input', { bubbles: true, inputType: 'insertFromPaste' }))
                    }
                    """);
                Assert.Equal("Unsaved changes", await page.Locator("#save-status").TextContentAsync());

                await page.Locator("#task-list .task-row").Filter(new() { HasText = "Anchor task" }).ClickAsync();
                await page.Locator("#unsaved-changes-overlay").WaitForAsync();
                await page.Locator("#unsaved-save-button").ClickAsync();
                await WaitForAppIdleAsync(page);
                Assert.Contains("Pasted via input event without keyup", await fixture.ReadTaskBodyAsync("HTML live input task"));

                // 3. TOAST UI Markdown mode + WYSIWYG tab: real typing right after mode switch marks dirty immediately.
                await page.Locator("#settings-button").ClickAsync();
                await page.Locator("[data-preference-select='editor-mode'] [data-value='MARKDOWN']").ClickAsync();
                await WaitForAppIdleAsync(page);
                await page.Locator("#settings-close-button").ClickAsync();

                await CreateTaskThroughDialogAsync(page, "Markdown WYSIWYG live task");
                await page.Locator("#editor-host .CodeMirror").First.WaitForAsync();

                // Switch TOAST UI to WYSIWYG tab, wait past the 150ms mode-switch echo guard, and type real characters.
                await page.Locator("#editor-host .te-switch-button.wysiwyg").ClickAsync();
                var wysiwygBody = page.Locator("#editor-host .te-ww-container .tui-editor-contents");
                await wysiwygBody.WaitForAsync();
                await page.WaitForTimeoutAsync(220);

                await wysiwygBody.ClickAsync();
                await page.Keyboard.TypeAsync("Typed live inside TOAST UI WYSIWYG");
                Assert.Equal("Unsaved changes", await page.Locator("#save-status").TextContentAsync());

                await page.Locator("#task-list .task-row").Filter(new() { HasText = "Anchor task" }).ClickAsync();
                await page.Locator("#unsaved-changes-overlay").WaitForAsync();
                await page.Locator("#unsaved-save-button").ClickAsync();
                await WaitForAppIdleAsync(page);

                Assert.Equal("Anchor task", await page.Locator("#task-title").InputValueAsync());
                Assert.Contains(
                    "Typed live inside TOAST UI WYSIWYG",
                    await fixture.ReadTaskBodyAsync("Markdown WYSIWYG live task"));
            });
    }

    private static int ReserveLoopbackPort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    private static void CopyDirectoryRecursive(string sourceDir, string destinationDir)
    {
        Directory.CreateDirectory(destinationDir);
        foreach (var file in Directory.GetFiles(sourceDir))
        {
            File.Copy(file, Path.Combine(destinationDir, Path.GetFileName(file)), overwrite: true);
        }

        foreach (var directory in Directory.GetDirectories(sourceDir))
        {
            CopyDirectoryRecursive(directory, Path.Combine(destinationDir, Path.GetFileName(directory)));
        }
    }

    private static void DeleteTempDirectoryWithRetry(string path)
    {
        for (var attempt = 1; attempt <= 12 && Directory.Exists(path); attempt++)
        {
            try
            {
                Directory.Delete(path, recursive: true);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                if (attempt < 12)
                {
                    Thread.Sleep(500);
                }
            }
        }
    }
}
