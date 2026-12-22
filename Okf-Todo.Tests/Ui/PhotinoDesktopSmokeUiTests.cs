using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using Microsoft.Playwright;

namespace Okf_Todo.UiTests;

public sealed partial class NewTaskDialogUiTests
{
    private const string DesktopSingleInstanceMutexName = "OkfTodoSingleInstance";
    private const string DesktopSmokeRunnerSemaphoreName = "OkfTodoDesktopSmokeTestRunner";
    private const string DesktopTestApplicationPathVariable = "OKF_TODO_TEST_APPLICATION_PATH";
    private const string DesktopInstallDirectoryVariable = "OKF_TODO_INSTALL_DIR";
    private const string OneByOneTransparentPngBase64 =
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNkYAAAAAYAAjCB0C8AAAAASUVORK5CYII=";

    /// <summary>
    /// End-to-end real-world test of the compiled Photino.NET + WebView2 desktop executable.
    /// Exercises every desktop integration boundary that headless Kestrel Playwright cannot cover:
    /// - Real Okf-Todo.exe startup, PhotinoServer static file server, and embedded manifest check
    /// - Single-instance mutex enforcement (blocking a second GUI launch while allowing --okf-command)
    /// - Genuine native Photino WebView2 IPC (window.external.sendMessage / chrome.webview, no fetch stub)
    /// - Custom app://image/&lt;id&gt; scheme handler (RegisterCustomSchemeHandler) under active CSP
    /// - File attachment upload over native IPC
    /// - Real typing inside TinyMCE iframe + Unsaved changes warning dialog + keyboard shortcuts (F9, F1, Escape)
    /// - Live HelpRuntimeContextService database/MCP path substitution in offline Help
    /// - Isolated --preferences-path persistence and Win32 WindowClosing window-bounds save
    /// </summary>
    [Fact]
    [Trait("Category", "DesktopSmoke")]
    public async Task PhotinoDesktopApp_RealWorldEndToEndCoversNativeBridgeCustomSchemeMutexAndLifecycle()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        using var runnerSemaphore = new Semaphore(1, 1, DesktopSmokeRunnerSemaphoreName);
        Assert.True(
            runnerSemaphore.WaitOne(TimeSpan.FromSeconds(120)),
            "Timed out waiting for another DesktopSmoke test to finish.");

        try
        {
        var executablePath = ResolveDesktopExecutableToTest();
        var applicationDirectory = Path.GetDirectoryName(executablePath)!;
        Assert.True(File.Exists(executablePath), $"Desktop executable to test was not found at {executablePath}.");

        var personalPreferencesPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Okf-Todo",
            "app-preferences.json");
        var personalPreferencesBefore = File.Exists(personalPreferencesPath)
            ? await File.ReadAllBytesAsync(personalPreferencesPath)
            : null;

        var testRoot = Path.Combine(Path.GetTempPath(), "Okf-Todo.PhotinoSmoke", Guid.NewGuid().ToString("N"));
        var databasePath = Path.Combine(testRoot, "photino-smoke.db");
        var preferencesPath = Path.Combine(testRoot, "photino-preferences.json");
        var webViewUserDataDir = Path.Combine(testRoot, "webview2-profile");
        var attachmentFilePath = Path.Combine(testRoot, "customer-log.txt");
        Directory.CreateDirectory(testRoot);
        Directory.CreateDirectory(webViewUserDataDir);
        await File.WriteAllTextAsync(attachmentFilePath, "Real Photino attachment content");

        var cdpPort = ReserveLoopbackPort();
        var logLines = new ConcurrentQueue<string>();
        var uiReadyTcs = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        Process? appProcess = null;
        IPlaywright? playwright = null;
        IBrowser? browser = null;

        try
        {
            var startInfo = new ProcessStartInfo
            {
                FileName = executablePath,
                WorkingDirectory = applicationDirectory,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            startInfo.ArgumentList.Add("--database-path");
            startInfo.ArgumentList.Add(databasePath);
            startInfo.ArgumentList.Add("--preferences-path");
            startInfo.ArgumentList.Add(preferencesPath);
            startInfo.Environment["WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS"] = $"--remote-debugging-port={cdpPort}";
            startInfo.Environment["WEBVIEW2_USER_DATA_FOLDER"] = webViewUserDataDir;

            appProcess = new Process { StartInfo = startInfo };
            DataReceivedEventHandler onOutput = (_, args) =>
            {
                if (args.Data is null)
                {
                    return;
                }

                logLines.Enqueue(args.Data);
                if (args.Data.Contains("Loading UI from http://localhost:", StringComparison.Ordinal))
                {
                    uiReadyTcs.TrySetResult(args.Data);
                }
            };
            appProcess.OutputDataReceived += onOutput;
            appProcess.ErrorDataReceived += onOutput;

            Assert.True(appProcess.Start());
            appProcess.BeginOutputReadLine();
            appProcess.BeginErrorReadLine();

            var exitedTask = appProcess.WaitForExitAsync();
            var startupCompleted = await Task.WhenAny(uiReadyTcs.Task, exitedTask, Task.Delay(TimeSpan.FromSeconds(45)));
            if (startupCompleted == exitedTask)
            {
                Assert.Fail(
                    $"Okf-Todo.exe exited prematurely with code 0x{appProcess.ExitCode:X8}.\n"
                    + string.Join(Environment.NewLine, logLines));
            }
            Assert.Same(uiReadyTcs.Task, startupCompleted);
            Assert.Contains(logLines, line => line.Contains("Static UI is ready at http://localhost:", StringComparison.Ordinal));

            await WaitForCdpEndpointAsync(cdpPort, appProcess);

            playwright = await Playwright.CreateAsync();
            browser = await playwright.Chromium.ConnectOverCDPAsync($"http://127.0.0.1:{cdpPort}");
            var page = await WaitForPhotinoPageAsync(browser);

            var browserErrors = new ConcurrentQueue<string>();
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
                    && response.Url.StartsWith("http://localhost:", StringComparison.OrdinalIgnoreCase))
                {
                    browserErrors.Enqueue($"HTTP {response.Status}: {response.Url}");
                }
            };

            await WaitForAppStartedAsync(page);

            // 1. Confirm genuine native Photino WebView2 IPC (no Kestrel fetch bridge adapter).
            Assert.True(await page.EvaluateAsync<bool>(
                """
                () => !String(window.chrome?.webview?.postMessage || '').includes('__ui-test/bridge')
                  && ((typeof window.external?.sendMessage === 'function') || Boolean(window.chrome?.webview))
                """));

            // 2. Single-instance mutex per database: a second GUI instance targeting the same database
            // exits cleanly before initializing preferences or UI, while --okf-command bypasses the mutex.
            var blockedPrefsDir = Path.Combine(testRoot, "second-instance-blocked-prefs");
            var blockedPrefsPath = Path.Combine(blockedPrefsDir, "prefs.json");
            using (var secondGui = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = executablePath,
                    WorkingDirectory = applicationDirectory,
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    ArgumentList = { "--database-path", databasePath, "--preferences-path", blockedPrefsPath }
                }
            })
            {
                Assert.True(secondGui.Start());
                var secondStdoutTask = secondGui.StandardOutput.ReadToEndAsync();
                var secondStderrTask = secondGui.StandardError.ReadToEndAsync();
                await secondGui.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(10));
                var secondOutput = (await secondStdoutTask) + (await secondStderrTask);
                Assert.Equal(0, secondGui.ExitCode);
                Assert.DoesNotContain("Static UI is ready at", secondOutput, StringComparison.Ordinal);
                Assert.False(Directory.Exists(blockedPrefsDir));
            }

            using (var okfCli = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = executablePath,
                    WorkingDirectory = applicationDirectory,
                    UseShellExecute = false,
                    RedirectStandardInput = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    ArgumentList = { "--okf-command", "--okf-database-path", databasePath }
                }
            })
            {
                Assert.True(okfCli.Start());
                await okfCli.StandardInput.WriteLineAsync("{\"messageId\":\"smoke-1\",\"type\":\"lookup.settings.get\",\"payload\":{}}");
                okfCli.StandardInput.Close();
                var cliJson = await okfCli.StandardOutput.ReadToEndAsync();
                await okfCli.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(15));
                Assert.True(okfCli.ExitCode == 0, $"--okf-command exited with {okfCli.ExitCode}: {cliJson}");
                using var cliDoc = JsonDocument.Parse(cliJson);
                Assert.True(cliDoc.RootElement.GetProperty("ok").GetBoolean(), cliJson);
            }

            // 3. Create tasks through the real UI over native Photino WebView2 IPC.
            await DismissFirstRunPromptAsync(page);

            await CreateTaskThroughDialogAsync(page, "Photino anchor task");
            await FocusEditorAsync(page);
            await page.Keyboard.PressAsync("Shift+F1");
            await page.Locator("#shortcuts-groups kbd").First.WaitForAsync();
            await page.Keyboard.PressAsync("Escape");
            await WaitForEditorFocusAsync(page);
            await page.Keyboard.PressAsync("F5");
            await page.Locator("#list-picker-query").WaitForAsync();
            await page.Keyboard.TypeAsync("All lists");
            await page.Keyboard.PressAsync("Enter");
            await WaitForListScopeAndTaskAsync(page, "All lists", "Photino anchor task");
            await WaitForFocusedTaskAsync(page, "Photino anchor task");
            await FocusEditorAsync(page);
            await page.Keyboard.PressAsync("Control+Tab");
            await WaitForListScopeAndTaskAsync(page, "Default list", "Photino anchor task");
            await WaitForFocusedTaskAsync(page, "Photino anchor task");
            await CreateTaskThroughDialogAsync(page, "Photino live task");
            await page.Locator(".tox-tinymce").WaitForAsync();

            // 4. Upload a file attachment over native Photino IPC.
            await page.Locator("#attachment-file").SetInputFilesAsync(attachmentFilePath);
            await WaitForAppIdleAsync(page);
            await page.Locator("#attachment-list").GetByText("customer-log.txt").WaitForAsync();

            // 5. Paste a real 1x1 PNG into TinyMCE so it uploads via native image.create IPC and
            // renders through PhotinoWindow.RegisterCustomSchemeHandler("app", ...) under CSP.
            var tinyFrame = page.FrameLocator(".tox-edit-area__iframe");
            var tinyBody = tinyFrame.Locator("body");
            await tinyBody.ClickAsync();
            await tinyBody.PressSequentiallyAsync("Typed inside real Photino WebView2 ");
            await tinyBody.EvaluateAsync(
                """
                (body, base64Png) => {
                  const binary = atob(base64Png)
                  const bytes = new Uint8Array(binary.length)
                  for (let index = 0; index < binary.length; index += 1) {
                    bytes[index] = binary.charCodeAt(index)
                  }
                  const file = new File([bytes], 'photino-pixel.png', { type: 'image/png' })
                  const dataTransfer = new DataTransfer()
                  dataTransfer.items.add(file)
                  const pasteEvent = new ClipboardEvent('paste', {
                    bubbles: true,
                    cancelable: true,
                    clipboardData: dataTransfer
                  })
                  body.dispatchEvent(pasteEvent)
                }
                """,
                OneByOneTransparentPngBase64);

            await page.WaitForFunctionAsync(
                """
                () => {
                  const iframe = document.querySelector('.tox-edit-area__iframe')
                  const img = iframe?.contentDocument?.querySelector('img[src^="app://image/"]')
                  return Boolean(img && img.complete && img.naturalWidth === 1 && img.naturalHeight === 1)
                }
                """);
            Assert.Equal("Unsaved changes", await page.Locator("#save-status").TextContentAsync());

            // 6. Switching to another task opens the Unsaved changes warning dialog; Save persists text + app://image/1.
            await page.Locator("#task-list .task-row")
                .Filter(new LocatorFilterOptions { HasText = "Photino anchor task" })
                .ClickAsync();
            await page.Locator("#unsaved-changes-overlay").WaitForAsync();
            Assert.Equal(
                "Save your changes before switching context?",
                await page.Locator("#unsaved-changes-message").TextContentAsync());
            await page.Locator("#unsaved-save-button").ClickAsync();
            await WaitForAppIdleAsync(page);
            Assert.Equal("Photino anchor task", await page.Locator("#task-title").InputValueAsync());

            var persistedBody = await ReadSqliteTaskBodyAsync(databasePath, "Photino live task");
            Assert.Contains("Typed inside real Photino WebView2", persistedBody);
            Assert.Contains("app://image/1", persistedBody);

            // 7. Re-open Photino live task, verify F4 (Star), F6 (Select), and F7 (... menu) in real WebView2, then complete via F9.
            await page.Locator("#task-list .task-row")
                .Filter(new LocatorFilterOptions { HasText = "Photino live task" })
                .ClickAsync();
            await WaitForAppIdleAsync(page);
            await page.Keyboard.PressAsync("F4");
            await WaitForAppIdleAsync(page);
            Assert.Equal("Task starred", await page.Locator("#save-status").TextContentAsync());
            await page.Keyboard.PressAsync("F6");
            Assert.Equal("1 selected", await page.Locator("#task-list-header-count").TextContentAsync());
            await page.Keyboard.PressAsync("F6");
            Assert.True(await page.Locator("#task-selection-bar").IsHiddenAsync());
            await page.Keyboard.PressAsync("F7");
            Assert.False(await page.Locator("#task-action-menu").IsHiddenAsync());
            await page.Keyboard.PressAsync("F7");
            Assert.True(await page.Locator("#task-action-menu").IsHiddenAsync());
            await page.Keyboard.PressAsync("F9");
            await WaitForAppIdleAsync(page);
            Assert.Equal("Active", await page.Locator("#task-list-title").TextContentAsync());
            await page.Locator("#task-undo-toast:not([hidden])").WaitForAsync();
            Assert.Equal("Task completed", await page.Locator("#task-undo-message").TextContentAsync());
            Assert.Equal("Photino anchor task", await page.Locator("#task-title").InputValueAsync());

            await page.Locator(".task-view-rail-button[data-task-view='completed']").ClickAsync();
            await WaitForAppIdleAsync(page);
            await page.Locator("#task-list .task-row")
                .Filter(new LocatorFilterOptions { HasText = "Photino live task" })
                .ClickAsync();
            await WaitForAppIdleAsync(page);
            Assert.Equal("Reopen", await page.Locator("#complete-button").TextContentAsync());
            await page.WaitForFunctionAsync(
                """
                () => {
                  const iframe = document.querySelector('#editor-host iframe')
                  const body = iframe?.contentDocument?.body
                  const img = body?.querySelector('img[src^="app://image/"]')
                  return body?.getAttribute('contenteditable') === 'false'
                    && Boolean(img && img.complete && img.naturalWidth === 1)
                }
                """);

            // 8. Press F1 to open offline Help and verify HelpRuntimeContextService injected live database and MCP paths.
            await page.Keyboard.PressAsync("F1");
            await page.Locator("#help-overlay:not([hidden])").WaitForAsync();
            await page.Locator("[data-help-topic='okf-layer']").ClickAsync();
            await page.WaitForFunctionAsync(
                "expectedPath => document.querySelector('#help-content')?.textContent?.includes(expectedPath) === true",
                databasePath);
            await page.Locator("[data-help-topic='mcp-server']").ClickAsync();
            await page.WaitForFunctionAsync(
                "() => document.querySelector('#help-content')?.textContent?.includes('mcp-config.json') === true");
            await page.Keyboard.PressAsync("Escape");
            await page.Locator("#help-overlay").WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Hidden
            });

            // 9. Save a preference (Dark color scheme) to the isolated --preferences-path file.
            await OpenAppearancePreferencesAsync(page);
            await page.Locator("[data-preference-select='color-scheme'] .preference-choice[data-value='DARK']").ClickAsync();
            await page.WaitForFunctionAsync(
                "() => document.querySelector('#save-status')?.textContent === 'Color scheme saved'");
            await WaitForAppIdleAsync(page);
            Assert.True(await page.EvaluateAsync<bool>("() => document.documentElement.classList.contains('theme-dark')"));
            await page.Locator("#settings-close-button").ClickAsync();

            Assert.True(
                browserErrors.IsEmpty,
                string.Join(Environment.NewLine, browserErrors));

            // 10. Close the Win32 Photino window gracefully so WindowClosing persists window bounds.
            if (appProcess.CloseMainWindow())
            {
                await appProcess.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(15));
            }
            else
            {
                await page.EvaluateAsync("() => window.close()");
                await appProcess.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(15));
            }

            Assert.Equal(0, appProcess.ExitCode);
            Assert.True(
                File.Exists(preferencesPath),
                $"Expected isolated preferences file at {preferencesPath}. Confirm {executablePath} is a current build that supports --preferences-path.");
            using var prefsDoc = JsonDocument.Parse(await File.ReadAllTextAsync(preferencesPath));
            Assert.Equal("DARK", prefsDoc.RootElement.GetProperty("colorScheme").GetString());
            Assert.True(prefsDoc.RootElement.TryGetProperty("windowIsMaximized", out _));
            Assert.Equal("okf-todo-latest.db", prefsDoc.RootElement.GetProperty("lastAutoBackupFileName").GetString());

            var closeLatestBackupPath = Path.Combine(testRoot, "Backups", "okf-todo-latest.db");
            Assert.True(
                File.Exists(closeLatestBackupPath),
                $"Expected WindowClosing to create rolling automatic backup at {closeLatestBackupPath}.");
            await using (var backupConn = new SqliteConnection($"Data Source={closeLatestBackupPath};Mode=ReadOnly;Pooling=False"))
            {
                await backupConn.OpenAsync();
                await using var checkCmd = backupConn.CreateCommand();
                checkCmd.CommandText = "SELECT COUNT(*) FROM TaskItems;";
                Assert.Equal(2L, Convert.ToInt64(await checkCmd.ExecuteScalarAsync()));
            }

            // Personal %LOCALAPPDATA%\Okf-Todo\app-preferences.json must remain completely untouched.
            if (personalPreferencesBefore is not null)
            {
                var personalPreferencesAfter = await File.ReadAllBytesAsync(personalPreferencesPath);
                Assert.Equal(personalPreferencesBefore, personalPreferencesAfter);
            }
        }
        finally
        {
            if (browser is not null)
            {
                try
                {
                    await browser.DisposeAsync();
                }
                catch
                {
                    // WebView2 process has normally exited via CloseMainWindow before CDP teardown.
                }
            }

            playwright?.Dispose();

            if (appProcess is { HasExited: false })
            {
                appProcess.Kill(entireProcessTree: true);
                await appProcess.WaitForExitAsync();
            }

            appProcess?.Dispose();
            SqliteConnection.ClearAllPools();
            DeleteTempDirectoryWithRetry(testRoot);

            if (personalPreferencesBefore is not null && File.Exists(personalPreferencesPath))
            {
                var currentBytes = await File.ReadAllBytesAsync(personalPreferencesPath);
                if (!currentBytes.AsSpan().SequenceEqual(personalPreferencesBefore))
                {
                    await File.WriteAllBytesAsync(personalPreferencesPath, personalPreferencesBefore);
                }
            }
        }
        }
        finally
        {
            runnerSemaphore.Release();
        }
    }

    private static string ResolveDesktopExecutableToTest()
    {
        var configuredExecutable = Environment.GetEnvironmentVariable(DesktopTestApplicationPathVariable);
        if (!string.IsNullOrWhiteSpace(configuredExecutable))
        {
            return Path.GetFullPath(configuredExecutable);
        }

        var configuredInstallDirectory = Environment.GetEnvironmentVariable(DesktopInstallDirectoryVariable);
        if (!string.IsNullOrWhiteSpace(configuredInstallDirectory))
        {
            return Path.Combine(Path.GetFullPath(configuredInstallDirectory), "Okf-Todo.exe");
        }

        var builtWwwroot = UiAppFixture.FindBuiltWwwroot();
        return Path.Combine(Path.GetDirectoryName(builtWwwroot)!, "Okf-Todo.exe");
    }

    private static async Task WaitForCdpEndpointAsync(int cdpPort, Process appProcess)
    {
        using var httpClient = new HttpClient { Timeout = TimeSpan.FromSeconds(2) };
        var endpoint = $"http://127.0.0.1:{cdpPort}/json/version";
        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(30);

        while (DateTime.UtcNow < deadline)
        {
            if (appProcess.HasExited)
            {
                throw new InvalidOperationException(
                    $"Okf-Todo.exe exited with code 0x{appProcess.ExitCode:X8} before WebView2 CDP was ready.");
            }

            try
            {
                using var response = await httpClient.GetAsync(endpoint);
                if (response.IsSuccessStatusCode)
                {
                    return;
                }
            }
            catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException)
            {
                // WebView2 is still initializing its remote debugging listener.
            }

            await Task.Delay(200);
        }

        throw new TimeoutException($"WebView2 CDP endpoint did not respond on port {cdpPort} within 30 seconds.");
    }

    private static async Task<IPage> WaitForPhotinoPageAsync(IBrowser browser)
    {
        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(20);
        while (DateTime.UtcNow < deadline)
        {
            var page = browser.Contexts
                .SelectMany(context => context.Pages)
                .FirstOrDefault(candidate => candidate.Url.Contains("/index.html", StringComparison.OrdinalIgnoreCase));
            if (page is not null)
            {
                return page;
            }

            await Task.Delay(150);
        }

        throw new TimeoutException("Could not locate the Photino index.html page over WebView2 CDP.");
    }

    private static async Task<string> ReadSqliteTaskBodyAsync(string databasePath, string title)
    {
        await using var connection = new SqliteConnection(
            $"Data Source={databasePath};Mode=ReadOnly;Pooling=False");
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT Body FROM TaskItems WHERE Title = $title;";
        command.Parameters.AddWithValue("$title", title);
        var result = await command.ExecuteScalarAsync();
        Assert.NotNull(result);
        return Convert.ToString(result) ?? string.Empty;
    }
}
