using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using Microsoft.Playwright;

namespace OkfTodo.InstalledContractTests;

public sealed class InstalledDesktopShowcaseCases
{
    private const int TotalChapters = 16;
    private const string DesktopSingleInstanceMutexName = "OkfTodoSingleInstance";
    private const string DesktopSmokeRunnerSemaphoreName = "OkfTodoDesktopSmokeTestRunner";

    // 24x24 teal badge with gold border so human viewers in Watch mode see a real image inside TinyMCE.
    private const string ShowcaseBadgePngBase64 =
        "iVBORw0KGgoAAAANSUhEUgAAABgAAAAYCAYAAADgdz34AAAAAXNSR0IArs4c6QAAAARnQU1BAACxjwv8YQUAAAAJcEhZcwAADsMAAA7DAcdvqGQAAABISURBVEhLY+Cd0vGflpgBRHydx00TPEwtQA9DUjG6WaMWYGB0s0YtwMDoZo1agIHRzRq1AAOjmzVqAQZGNwvDAmriYWQBLTEAwu5CgAamyQkAAAAASUVORK5CYII=";

    private const string SupportListName = "Support";
    private const string ReleaseListName = "Release 1.1";
    private const string IncidentTaskTitle = "Investigate production login timeout";
    private const string ReleaseTaskTitle = "Publish v1.1 release checklist";
    private const string LegacyScriptTaskTitle = "Archive legacy diagnostics script";

    [GuiShowcaseFact]
    [Trait("Category", "DesktopShowcase")]
    public async Task InstalledDesktopApp_InteractiveFullUseCaseShowcaseCoversEndToEndWorkflows()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        var guiMode = DesktopGuiTestSettings.ResolveMode();
        if (guiMode == DesktopGuiMode.Smoke)
        {
            return;
        }

        using var runnerSemaphore = new Semaphore(1, 1, DesktopSmokeRunnerSemaphoreName);
        Assert.True(
            runnerSemaphore.WaitOne(TimeSpan.FromSeconds(180)),
            "Timed out waiting for another desktop GUI test to finish.");

        try
        {
            var personalWindowMutexHeld = Mutex.TryOpenExisting(DesktopSingleInstanceMutexName, out var existingMutex);
            existingMutex?.Dispose();

            var product = InstalledProduct.Load();
            var personalPreferencesPath = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Okf-Todo",
                "app-preferences.json");
            var personalPreferencesBefore = File.Exists(personalPreferencesPath)
                ? await File.ReadAllBytesAsync(personalPreferencesPath)
                : null;

            var testRoot = Path.Combine(
                Path.GetTempPath(),
                "Okf-Todo.InstalledContractTests",
                $"desktop-showcase-{Guid.NewGuid():N}");
            var databasePath = Path.Combine(testRoot, "installed-desktop-showcase.db");
            var preferencesPath = Path.Combine(testRoot, "installed-desktop-preferences.json");
            var webViewProfilePath = Path.Combine(testRoot, "webview2-profile");
            var attachmentFilePath = Path.Combine(testRoot, "release-diagnostics.log");
            const string attachmentContent = "2026-12-21T10:55:00Z gateway=node-2 status=504 elapsed_ms=30012\n";
            var expectedAttachmentBytes = Encoding.UTF8.GetBytes(attachmentContent);
            var expectedAttachmentSha256 = Convert.ToHexString(SHA256.HashData(expectedAttachmentBytes)).ToLowerInvariant();

            Directory.CreateDirectory(testRoot);
            Directory.CreateDirectory(webViewProfilePath);
            await File.WriteAllBytesAsync(attachmentFilePath, expectedAttachmentBytes);
            await File.WriteAllTextAsync(
                preferencesPath,
                "{\"windowWidth\":1480,\"windowHeight\":940,\"windowIsMaximized\":false}");

            var cdpPort = ReserveLoopbackPort();
            var logLines = new ConcurrentQueue<string>();
            var uiLoadingTcs = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
            Process? appProcess = null;
            IPlaywright? playwright = null;
            IBrowser? browser = null;

            try
            {
                var startInfo = new ProcessStartInfo
                {
                    FileName = product.ApplicationPath,
                    WorkingDirectory = product.RootPath,
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                };
                startInfo.ArgumentList.Add("--database-path");
                startInfo.ArgumentList.Add(databasePath);
                startInfo.ArgumentList.Add("--preferences-path");
                startInfo.ArgumentList.Add(preferencesPath);
                startInfo.Environment["WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS"] = $"--remote-debugging-port={cdpPort}";
                startInfo.Environment["WEBVIEW2_USER_DATA_FOLDER"] = webViewProfilePath;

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
                        uiLoadingTcs.TrySetResult(args.Data);
                    }
                };
                appProcess.OutputDataReceived += onOutput;
                appProcess.ErrorDataReceived += onOutput;

                Assert.True(appProcess.Start());
                appProcess.BeginOutputReadLine();
                appProcess.BeginErrorReadLine();

                var exitedTask = appProcess.WaitForExitAsync();
                var completed = await Task.WhenAny(uiLoadingTcs.Task, exitedTask, Task.Delay(TimeSpan.FromSeconds(45)));
                if (completed == exitedTask)
                {
                    var hint = personalWindowMutexHeld && appProcess.ExitCode == 0 && logLines.IsEmpty
                        ? " (Close any open personal OKF Todo window before running the showcase.)"
                        : string.Empty;
                    Assert.Fail(
                        $"Installed Okf-Todo.exe exited prematurely with code 0x{appProcess.ExitCode:X8}{hint}.\n"
                        + string.Join(Environment.NewLine, logLines));
                }

                Assert.Same(uiLoadingTcs.Task, completed);
                Assert.Contains(
                    logLines,
                    line => line.Contains("Static UI is ready at http://localhost:", StringComparison.Ordinal));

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

                var pacer = new DesktopGuiPacer(page, guiMode, TotalChapters);
                await pacer.WaitForAppIdleAsync();
                Assert.True(
                    await page.Locator("#task-type option").CountAsync() > 0,
                    "Expected task lookups to be loaded on startup.");

                appProcess.Refresh();
                pacer.TryBringWindowToFront(appProcess.MainWindowHandle);

                // =========================================================================
                // CHAPTER 1: First-Run Dialog, Sample Data Exploration & Safe Sample Removal
                // =========================================================================
                await pacer.BeginChapterAsync(
                    1,
                    "First-Run & Sample Data",
                    "Verifying native Photino IPC, single-instance lock, and 50 sample tasks");

                Assert.True(await page.EvaluateAsync<bool>(
                    """
                    () => !String(window.chrome?.webview?.postMessage || '').includes('__ui-test/bridge')
                      && ((typeof window.external?.sendMessage === 'function') || Boolean(window.chrome?.webview))
                    """));

                await AssertSecondGuiBlockedAndOkfCommandAllowedAsync(product, databasePath, testRoot);

                await page.Locator("#first-run-overlay:not([hidden])").WaitForAsync();
                await pacer.ClickAsync(
                    page.Locator("#first-run-sample-button"),
                    "Loading 50 sample tasks from the first-run dialog");
                await page.WaitForFunctionAsync("() => document.querySelectorAll('#task-list .task-row').length === 30");
                Assert.Equal(50L, await QueryScalarInt64Async(databasePath, "SELECT COUNT(*) FROM TaskItems WHERE IsSampleData = 1;"));
                await pacer.NoteVerifiedAsync("50 sample tasks seeded into disposable SQLite database");

                if (await page.Locator("#task-selection-coachmark").IsVisibleAsync())
                {
                    await pacer.ClickAsync(
                        page.Locator("#task-selection-coachmark-dismiss"),
                        "Dismissing task selection coachmark",
                        waitForIdle: false);
                }

                await pacer.ClickAsync(page.Locator("#settings-button"), "Opening Settings", waitForIdle: false);
                await page.Locator("#settings-overlay:not([hidden])").WaitForAsync();
                await pacer.ClickAsync(
                    page.Locator("[data-preference-section='database']"),
                    "Opening Data & maintenance");
                if (await page.Locator("#auto-backup-directory").CountAsync() > 0)
                {
                    await page.WaitForFunctionAsync(
                        "() => (document.querySelector('#auto-backup-directory')?.textContent?.trim()?.length ?? 0) > 0");
                }

                await pacer.ClickAsync(
                    page.Locator("#reset-empty-database-button"),
                    "Testing full database reset confirmation gate (then cancelling)",
                    waitForIdle: false);
                await page.Locator("#database-reset-overlay:not([hidden])").WaitForAsync();
                Assert.True(await page.Locator("#database-reset-confirm-button").IsDisabledAsync());
                await pacer.FillOrTypeAsync(
                    page.Locator("#database-reset-confirmation"),
                    "reset database",
                    "Typing RESET DATABASE confirmation phrase");
                Assert.False(await page.Locator("#database-reset-confirm-button").IsDisabledAsync());
                await pacer.ClickAsync(
                    page.Locator("#database-reset-cancel-button"),
                    "Cancelling full reset safely",
                    waitForIdle: false);

                if (await page.Locator("[data-preference-section='sample-data']").CountAsync() > 0)
                {
                    await pacer.ClickAsync(
                        page.Locator("[data-preference-section='sample-data']"),
                        "Opening Sample data");
                }
                await page.Locator("#remove-sample-data-button:not([hidden])").WaitForAsync();

                await pacer.ClickAsync(
                    page.Locator("#remove-sample-data-button"),
                    "Removing marked sample data",
                    waitForIdle: false);
                await page.Locator("#confirmation-overlay:not([hidden])").WaitForAsync();
                await pacer.ClickAsync(
                    page.Locator("#confirmation-confirm-button"),
                    "Confirming sample data removal");
                await page.WaitForFunctionAsync(
                    "() => document.querySelector('#sample-data-status')?.textContent?.includes('50 sample tasks removed') === true");
                Assert.Equal(0L, await QueryScalarInt64Async(databasePath, "SELECT COUNT(*) FROM TaskItems;"));

                if (await page.Locator("#first-run-overlay").IsVisibleAsync())
                {
                    await pacer.ClickAsync(
                        page.Locator("#first-run-skip-button"),
                        "Skipping first-run prompt on clean workspace",
                        waitForIdle: false);
                    await page.Locator("#first-run-overlay").WaitForAsync(new() { State = WaitForSelectorState.Hidden });
                }

                if (await page.Locator("#settings-overlay").IsVisibleAsync())
                {
                    await NormalizeBaselinePreferencesInOpenSettingsAsync(pacer);
                    await pacer.ClickAsync(page.Locator("#settings-close-button"), "Closing Settings", waitForIdle: false);
                    await page.Locator("#settings-overlay").WaitForAsync(new() { State = WaitForSelectorState.Hidden });
                }
                await pacer.NoteVerifiedAsync("Sample data removed cleanly; workspace ready for user tasks");

                // =========================================================================
                // CHAPTER 2: Task Lists Manager (Create, Rename, Delete & Reorder)
                // =========================================================================
                await pacer.BeginChapterAsync(
                    2,
                    "Task Lists Manager",
                    "Creating, renaming, deleting, and reordering concrete task lists");

                await pacer.ClickAsync(
                    page.Locator("#manage-task-lists-button"),
                    "Opening Manage lists dialog",
                    waitForIdle: false);
                await page.Locator("#task-lists-overlay:not([hidden])").WaitForAsync();

                await pacer.ClickAsync(page.Locator("#task-list-new-button"), "Starting new list", waitForIdle: false);
                await pacer.FillOrTypeAsync(page.Locator("#task-list-detail-name"), "Support draft", "Naming draft list");
                await pacer.ClickAsync(page.Locator("#task-list-detail-save"), "Saving draft list");
                await page.WaitForFunctionAsync("() => document.querySelectorAll('#task-list-switcher option').length === 3");

                await pacer.FillOrTypeAsync(page.Locator("#task-list-detail-name"), SupportListName, "Renaming list to Support");
                await pacer.ClickAsync(page.Locator("#task-list-detail-save"), "Saving renamed Support list");
                await page.WaitForFunctionAsync(
                    "name => [...document.querySelectorAll('#task-list-switcher option')].some(o => o.textContent === name)",
                    SupportListName);

                await pacer.ClickAsync(page.Locator("#task-list-new-button"), "Adding Release 1.1 list", waitForIdle: false);
                await pacer.FillOrTypeAsync(page.Locator("#task-list-detail-name"), ReleaseListName, "Naming Release 1.1 list");
                await pacer.ClickAsync(page.Locator("#task-list-detail-save"), "Saving Release 1.1 list");
                await page.WaitForFunctionAsync("() => document.querySelectorAll('#task-list-switcher option').length === 4");

                await pacer.ClickAsync(page.Locator("#task-list-new-button"), "Adding disposable Temporary list", waitForIdle: false);
                await pacer.FillOrTypeAsync(page.Locator("#task-list-detail-name"), "Temporary", "Naming Temporary list");
                await pacer.ClickAsync(page.Locator("#task-list-detail-save"), "Saving Temporary list");
                await page.WaitForFunctionAsync("() => document.querySelectorAll('#task-list-switcher option').length === 5");

                await pacer.ClickAsync(
                    TaskListManagerRow(page, "Temporary").Locator(".task-list-manager-select"),
                    "Selecting Temporary list for deletion",
                    waitForIdle: false);
                await pacer.ClickAsync(page.Locator("#task-list-delete-button"), "Deleting Temporary list", waitForIdle: false);
                await page.Locator("#task-list-delete-overlay:not([hidden])").WaitForAsync();
                await pacer.ClickAsync(page.Locator("#task-list-delete-confirm"), "Confirming list deletion");
                await page.WaitForFunctionAsync("() => document.querySelectorAll('#task-list-switcher option').length === 4");

                await TaskListManagerRow(page, SupportListName).DragToAsync(TaskListManagerRow(page, "Default list"));
                await pacer.WaitForAppIdleAsync();
                await page.WaitForFunctionAsync("() => document.querySelector('#save-status')?.textContent === 'List order saved'");
                Assert.Equal(
                    SupportListName,
                    await page.Locator(".task-list-manager-row").First.Locator(".task-list-manager-name").TextContentAsync());

                await pacer.ClickAsync(page.Locator("#task-lists-close-button"), "Closing Manage lists", waitForIdle: false);
                await page.Locator("#task-lists-overlay").WaitForAsync(new() { State = WaitForSelectorState.Hidden });
                await pacer.NoteVerifiedAsync("Support, Release 1.1, and Default list created and ordered");

                // =========================================================================
                // CHAPTER 3: Task Creation, All Lists Scope & Function-Key Shortcuts (F2, F8)
                // =========================================================================
                await pacer.BeginChapterAsync(
                    3,
                    "Task Creation & Hotkeys",
                    "Creating tasks across lists via New task dialog, F2, and F8 Save");

                await pacer.SelectByValueAsync(page.Locator("#task-list-switcher"), "ALL", "Switching scope to All lists");
                await CreateTaskInListAsync(pacer, IncidentTaskTitle, SupportListName, useShortcuts: false);
                await CreateTaskInListAsync(pacer, ReleaseTaskTitle, ReleaseListName, useShortcuts: true);
                await CreateTaskInListAsync(pacer, LegacyScriptTaskTitle, "Default list", useShortcuts: false);

                Assert.Equal("Default list", await page.Locator(".task-row.is-selected .task-list-pill").TextContentAsync());
                Assert.Equal(3L, await QueryScalarInt64Async(databasePath, "SELECT COUNT(*) FROM TaskItems;"));
                await pacer.NoteVerifiedAsync("3 tasks created across Support, Release 1.1, and Default list");

                // =========================================================================
                // CHAPTER 4: Rich Metadata, Optional Sections, Select2 Tags & F8 Save
                // =========================================================================
                await pacer.BeginChapterAsync(
                    4,
                    "Metadata, Optional Fields & Tags",
                    "Enabling Owner, Responsible, Source, and Relationships and saving via F8");

                await OpenSettingsSectionAsync(pacer, "task-details", "Opening Task details preferences");
                await pacer.CheckAsync(page.Locator("#show-source-fields"), true, "Enabling Source fields");
                await pacer.CheckAsync(page.Locator("#show-owner"), true, "Enabling Owner field");
                await pacer.CheckAsync(page.Locator("#show-responsible"), true, "Enabling Responsible field");
                await pacer.CheckAsync(page.Locator("#show-relationships"), true, "Enabling Relationships section");
                await CloseSettingsAsync(pacer);

                await SelectTaskRowAsync(pacer, IncidentTaskTitle);
                await pacer.SelectByValueAsync(page.Locator("#task-type"), "ERROR", "Setting Task type to Error", waitForIdle: false);
                await pacer.SelectByValueAsync(page.Locator("#task-priority"), "URGENT", "Setting Priority to Urgent", waitForIdle: false);

                var yesterdayIso = DateTime.Today.AddDays(-1).ToString("yyyy-MM-dd");
                await pacer.FillOrTypeAsync(
                    page.Locator("#task-deadline"),
                    yesterdayIso,
                    $"Setting overdue deadline ({yesterdayIso})",
                    humanTypeInWatch: false);
                await pacer.FillOrTypeAsync(page.Locator("#task-owner"), "Platform Support", "Setting Owner");
                await pacer.FillOrTypeAsync(page.Locator("#task-responsible"), "Anna Jensen", "Setting Responsible");
                await pacer.SelectByValueAsync(page.Locator("#task-source"), "EMAIL", "Setting Source to Email", waitForIdle: false);
                await pacer.FillOrTypeAsync(page.Locator("#task-source-reference"), "INC-4021", "Setting Source reference");
                await pacer.FillOrTypeAsync(
                    page.Locator("#task-source-url"),
                    "https://example.invalid/incidents/4021",
                    "Setting Source URL",
                    humanTypeInWatch: false);

                var tagSearchInput = page.Locator(".tags-field .select2-search__field");
                await tagSearchInput.ClickAsync();
                foreach (var tag in new[] { "auth", "production", "temp-tag" })
                {
                    await tagSearchInput.PressSequentiallyAsync(
                        tag,
                        new() { Delay = pacer.IsWatch ? 22 : 0 });
                    await page.Locator(".tags-field .select2-results__option--highlighted")
                        .Filter(new() { HasText = tag })
                        .WaitForAsync();
                    await tagSearchInput.PressAsync("Enter");
                    await page.Locator(".tags-field .select2-selection__choice")
                        .Filter(new() { HasText = tag })
                        .WaitForAsync();
                }

                var tempChip = page.Locator(".tags-field .select2-selection__choice")
                    .Filter(new() { HasText = "temp-tag" });
                await pacer.ClickAsync(
                    tempChip.Locator(".select2-selection__choice__remove"),
                    "Removing 'temp-tag' chip",
                    waitForIdle: false);
                await tempChip.WaitForAsync(new() { State = WaitForSelectorState.Detached });
                await page.Locator("#task-title").ClickAsync();

                await pacer.PressShortcutAsync("F8", "Saving task metadata and tags");
                Assert.Equal("Saved", await page.Locator("#save-status").TextContentAsync());
                Assert.Equal(
                    "Platform Support|Anna Jensen|INC-4021",
                    await QueryScalarStringAsync(
                        databasePath,
                        "SELECT Owner || '|' || Responsible || '|' || SourceReference FROM TaskItems WHERE Title = $title;",
                        ("$title", IncidentTaskTitle)));
                Assert.Equal(2L, await QueryScalarInt64Async(databasePath, "SELECT COUNT(*) FROM TaskTaskTags;"));
                await pacer.NoteVerifiedAsync("Urgent overdue incident metadata and tags persisted in SQLite");

                // =========================================================================
                // CHAPTER 5: TinyMCE HTML Editor, Inline Image (app://image/<id>) & Unsaved Guard
                // =========================================================================
                await pacer.BeginChapterAsync(
                    5,
                    "HTML Editor & Inline Images",
                    "Typing in TinyMCE, pasting a PNG via app://image/1, and testing Unsaved dialog");

                await page.Locator(".tox-tinymce").WaitForAsync();
                var tinyBody = page.FrameLocator(".tox-edit-area__iframe").Locator("body");
                await tinyBody.ClickAsync();
                await tinyBody.PressSequentiallyAsync(
                    "Customer sees 504 gateway timeout after 30s. ",
                    new() { Delay = pacer.IsWatch ? 18 : 0 });

                await tinyBody.EvaluateAsync(
                    """
                    (body, base64Png) => {
                      const binary = atob(base64Png);
                      const bytes = new Uint8Array(binary.length);
                      for (let i = 0; i < binary.length; i += 1) {
                        bytes[i] = binary.charCodeAt(i);
                      }
                      const file = new File([bytes], 'incident-badge.png', { type: 'image/png' });
                      const dt = new DataTransfer();
                      dt.items.add(file);
                      body.dispatchEvent(new ClipboardEvent('paste', {
                        bubbles: true,
                        cancelable: true,
                        clipboardData: dt
                      }));
                    }
                    """,
                    ShowcaseBadgePngBase64);

                await page.WaitForFunctionAsync(
                    """
                    () => {
                      const iframe = document.querySelector('.tox-edit-area__iframe');
                      const img = iframe?.contentDocument?.querySelector('img[src^="app://image/"]');
                      return Boolean(img && img.complete && img.naturalWidth === 24 && img.naturalHeight === 24);
                    }
                    """);
                Assert.Equal("Unsaved changes", await page.Locator("#save-status").TextContentAsync());

                await pacer.ClickAsync(
                    TaskRow(page, ReleaseTaskTitle),
                    "Switching task with unsaved edits to trigger warning dialog",
                    waitForIdle: false);
                await page.Locator("#unsaved-changes-overlay:not([hidden])").WaitForAsync();
                await pacer.ClickAsync(
                    page.Locator("#unsaved-cancel-button"),
                    "Testing Cancel on Unsaved changes dialog (stays on current task)",
                    waitForIdle: false);
                Assert.Equal(IncidentTaskTitle, await page.Locator("#task-title").InputValueAsync());

                await pacer.ClickAsync(
                    TaskRow(page, ReleaseTaskTitle),
                    "Switching task again and choosing Save",
                    waitForIdle: false);
                await page.Locator("#unsaved-changes-overlay:not([hidden])").WaitForAsync();
                await pacer.ClickAsync(
                    page.Locator("#unsaved-save-button"),
                    "Saving HTML body and embedded image before switching");
                Assert.Equal(ReleaseTaskTitle, await page.Locator("#task-title").InputValueAsync());

                var persistedImageId = await QueryScalarInt64Async(databasePath, "SELECT Id FROM Images ORDER BY Id DESC LIMIT 1;");
                Assert.True(persistedImageId > 0);
                var persistedIncidentBody = await QueryScalarStringAsync(
                    databasePath,
                    "SELECT Body FROM TaskItems WHERE Title = $title;",
                    ("$title", IncidentTaskTitle));
                Assert.Contains("504 gateway timeout", persistedIncidentBody);
                Assert.Contains($"app://image/{persistedImageId}", persistedIncidentBody);
                await pacer.NoteVerifiedAsync($"TinyMCE HTML and custom app://image/{persistedImageId} scheme persisted");

                // =========================================================================
                // CHAPTER 6: Markdown Body Editor (TOAST UI WYSIWYG + Source + Link Popover)
                // =========================================================================
                await pacer.BeginChapterAsync(
                    6,
                    "Markdown Editor (WYSIWYG & Source)",
                    "Formatting Markdown via WYSIWYG toolbar, inline link popover, and CodeMirror");

                await OpenSettingsSectionAsync(pacer, "general", "Switching default editor mode to Markdown");
                await pacer.ClickAsync(
                    page.Locator("[data-preference-select='editor-mode'] .preference-choice[data-value='MARKDOWN']"),
                    "Selecting Markdown editor mode");
                await CloseSettingsAsync(pacer);

                await page.WaitForFunctionAsync("() => window.Editor && window.Editor.getMode() === 'markdown'");
                if (await page.EvaluateAsync<string>("() => window.Editor.getMarkdownEditType()") != "WYSIWYG")
                {
                    await pacer.ClickAsync(
                        page.Locator("#editor-host .te-switch-button.wysiwyg"),
                        "Switching Markdown editor tab to WYSIWYG",
                        waitForIdle: false);
                    await page.WaitForFunctionAsync("() => window.Editor.getMarkdownEditType() === 'WYSIWYG'");
                }

                var wysiwygSurface = page.Locator("#editor-host .te-ww-container .tui-editor-contents[contenteditable='true']");
                await wysiwygSurface.WaitForAsync();
                await wysiwygSurface.ClickAsync();

                var hasInlineLinkPopover = await page.Locator("#editor-host .markdown-link-popover").CountAsync() > 0;
                if (hasInlineLinkPopover)
                {
                    await page.Keyboard.TypeAsync("Release Verification", new() { Delay = pacer.IsWatch ? 18 : 0 });
                    await pacer.ClickAsync(
                        page.Locator("#editor-host [data-markdown-command='heading']"),
                        "Applying H1 heading in Markdown WYSIWYG",
                        waitForIdle: false);
                    await page.WaitForFunctionAsync("() => Boolean(document.querySelector('#editor-host .te-ww-container h1'))");

                    await wysiwygSurface.PressAsync("End");
                    await page.Keyboard.PressAsync("Enter");
                    await page.Keyboard.TypeAsync("All contract checks green. ", new() { Delay = pacer.IsWatch ? 16 : 0 });

                    var linkButton = page.Locator("#editor-host [data-markdown-command='link']");
                    var linkUrlInput = page.Locator("#editor-host .markdown-link-url-input");
                    await pacer.ClickAsync(linkButton, "Opening inline Markdown link popover", waitForIdle: false);
                    await pacer.FillOrTypeAsync(linkUrlInput, "https://aborted.example.invalid", "Testing Escape cancel on link popover", humanTypeInWatch: false);
                    await linkUrlInput.PressAsync("Escape");
                    Assert.False(await page.Locator("#editor-host .markdown-link-popover").IsVisibleAsync());

                    await pacer.ClickAsync(linkButton, "Inserting documentation link via popover", waitForIdle: false);
                    await pacer.FillOrTypeAsync(linkUrlInput, "https://dalby.md/projects/okf-todo", "Entering project URL", humanTypeInWatch: false);
                    await pacer.ClickAsync(
                        page.Locator("#editor-host .markdown-link-insert-button"),
                        "Confirming link insertion",
                        waitForIdle: false);

                    await pacer.ClickAsync(
                        page.Locator("#editor-host .te-switch-button.markdown"),
                        "Switching tab to raw Markdown source (CodeMirror)",
                        waitForIdle: false);
                    await page.WaitForFunctionAsync("() => window.Editor.getMarkdownEditType() === 'MARKDOWN'");
                }
                else
                {
                    await page.Keyboard.TypeAsync("All contract checks green.", new() { Delay = pacer.IsWatch ? 16 : 0 });
                    await pacer.ClickAsync(
                        page.Locator("#editor-host .te-switch-button.markdown"),
                        "Switching tab to raw Markdown source (CodeMirror)",
                        waitForIdle: false);
                    await page.WaitForFunctionAsync("() => window.Editor.getMarkdownEditType() === 'MARKDOWN'");

                    await page.EvaluateAsync("() => window.Editor.load('')");
                    await pacer.ClickAsync(
                        page.Locator("#editor-host [data-markdown-command='heading']"),
                        "Inserting Markdown H1 heading prefix via toolbar",
                        waitForIdle: false);
                    await page.Keyboard.TypeAsync("Release Verification\n\nAll contract checks green. ", new() { Delay = pacer.IsWatch ? 16 : 0 });
                    await page.EvaluateAsync("() => window.Editor.insertLink('https://dalby.md/projects/okf-todo', 'OKF Todo')");
                }

                var markdownText = await page.EvaluateAsync<string>("() => window.Editor.getMarkdown()");
                Assert.Contains("# Release Verification", markdownText);
                Assert.Contains("https://dalby.md/projects/okf-todo", markdownText);

                await pacer.ClickAsync(page.Locator("#save-button"), "Saving Markdown body");
                Assert.Equal("Saved", await page.Locator("#save-status").TextContentAsync());
                Assert.Equal(
                    "MARKDOWN",
                    await QueryScalarStringAsync(
                        databasePath,
                        "SELECT bf.Code FROM TaskItems t JOIN BodyFormats bf ON bf.Id = t.BodyFormatId WHERE t.Title = $title;",
                        ("$title", ReleaseTaskTitle)));

                await OpenSettingsSectionAsync(pacer, "general", "Restoring HTML default editor mode");
                await pacer.ClickAsync(
                    page.Locator("[data-preference-select='editor-mode'] .preference-choice[data-value='HTML']"),
                    "Selecting HTML editor mode");
                await CloseSettingsAsync(pacer);
                await page.WaitForFunctionAsync("() => window.Editor && window.Editor.getMode() === 'html'");
                await pacer.NoteVerifiedAsync("Markdown WYSIWYG, link authoring, and CodeMirror source saved");

                // =========================================================================
                // CHAPTER 7: Checklists & Diagnostic File Attachments
                // =========================================================================
                await pacer.BeginChapterAsync(
                    7,
                    "Checklists & File Attachments",
                    "Adding, completing, reordering, and deleting checklist items plus SHA-256 attachment");

                foreach (var itemText in new[] { "Run unit test suite", "Verify MSIX manifest", "Remove temporary note" })
                {
                    await pacer.FillOrTypeAsync(page.Locator("#checklist-new-text"), itemText, $"Adding checklist step '{itemText}'");
                    await pacer.ClickAsync(page.Locator("#checklist-add-button"), "Saving checklist item");
                }

                var checklistRows = page.Locator("#checklist-list .checklist-row");
                Assert.Equal(3, await checklistRows.CountAsync());
                await pacer.CheckAsync(checklistRows.Nth(0).Locator(".checklist-completed"), true, "Completing checklist step 1");
                await pacer.CheckAsync(checklistRows.Nth(1).Locator(".checklist-completed"), true, "Completing checklist step 2");
                Assert.Equal("2/3", await page.Locator("#checklist-progress").TextContentAsync());

                await pacer.CheckAsync(checklistRows.Nth(1).Locator(".checklist-completed"), false, "Reopening checklist step 2");
                Assert.Equal("1/3", await page.Locator("#checklist-progress").TextContentAsync());
                await pacer.CheckAsync(checklistRows.Nth(1).Locator(".checklist-completed"), true, "Completing checklist step 2 again");
                await pacer.ClickAsync(checklistRows.Nth(1).Locator(".checklist-move-up"), "Moving checklist step 2 to top");
                await pacer.ClickAsync(
                    checklistRows.Nth(2).Locator(".checklist-delete"),
                    "Deleting disposable 3rd checklist step",
                    waitForIdle: false);
                await page.Locator("#confirmation-overlay:not([hidden])").WaitForAsync();
                await pacer.ClickAsync(page.Locator("#confirmation-confirm-button"), "Confirming checklist item deletion");
                Assert.Equal("2/2", await page.Locator("#checklist-progress").TextContentAsync());

                await page.Locator("#attachment-file").SetInputFilesAsync(attachmentFilePath);
                await pacer.WaitForAppIdleAsync();
                await page.Locator("#attachment-list").GetByText("release-diagnostics.log").WaitForAsync();
                Assert.Equal(
                    expectedAttachmentSha256,
                    (await QueryScalarStringAsync(
                        databasePath,
                        "SELECT lower(Sha256Hash) FROM TaskAttachments WHERE FileName = 'release-diagnostics.log';")));
                await pacer.NoteVerifiedAsync("Checklist 2/2 progress and SHA-256 file attachment stored");

                // =========================================================================
                // CHAPTER 8: Typed Relationships, Cross-List Navigation & Hidden Context
                // =========================================================================
                await pacer.BeginChapterAsync(
                    8,
                    "Relationships & Hidden Context",
                    "Linking tasks across lists, following the link, and testing Additional details folding");

                await pacer.SelectByLabelAsync(
                    page.Locator("#relationship-task"),
                    IncidentTaskTitle,
                    "Selecting related Support incident task",
                    waitForIdle: false);
                await pacer.ClickAsync(page.Locator("#relationship-add-button"), "Creating typed relationship");
                await page.Locator("#relationships-list .relationship-row").WaitForAsync();

                await pacer.SelectByLabelAsync(
                    page.Locator("#task-list-switcher"),
                    ReleaseListName,
                    "Scoping header to Release 1.1 list before cross-list jump");
                await SelectTaskRowAsync(pacer, ReleaseTaskTitle);

                await pacer.ClickAsync(
                    page.Locator("#relationships-list .relationship-open").First,
                    "Following relationship link across lists to Support incident");
                Assert.Equal(IncidentTaskTitle, await page.Locator("#task-title").InputValueAsync());
                Assert.Equal(
                    SupportListName,
                    await page.Locator("#task-list-switcher option:checked").TextContentAsync());

                await OpenSettingsSectionAsync(pacer, "task-details", "Hiding Source and Relationships to test disclosure banner");
                await pacer.CheckAsync(page.Locator("#show-source-fields"), false, "Hiding Source section");
                await pacer.CheckAsync(page.Locator("#show-relationships"), false, "Hiding Relationships section");
                await CloseSettingsAsync(pacer);

                await page.Locator("#task-hidden-context:not([hidden])").WaitForAsync();
                Assert.Contains("Source", await page.Locator("#task-hidden-context-summary").TextContentAsync());
                Assert.Contains("Relationships (1)", await page.Locator("#task-hidden-context-summary").TextContentAsync());
                await pacer.ClickAsync(
                    page.Locator("#task-hidden-context-toggle"),
                    "Revealing hidden context for current task",
                    waitForIdle: false);
                Assert.False(await page.Locator(".source-grid").IsHiddenAsync());
                Assert.False(await page.Locator(".relationships-section").IsHiddenAsync());

                await OpenSettingsSectionAsync(pacer, "task-details", "Re-enabling Source and Relationships visibility");
                await pacer.CheckAsync(page.Locator("#show-source-fields"), true, "Showing Source section");
                await pacer.CheckAsync(page.Locator("#show-relationships"), true, "Showing Relationships section");
                await CloseSettingsAsync(pacer);
                await pacer.NoteVerifiedAsync("Cross-list relationship navigation and hidden-context banner verified");

                // =========================================================================
                // CHAPTER 9: Timeline History, Comments & Activity Filtering
                // =========================================================================
                await pacer.BeginChapterAsync(
                    9,
                    "Timeline & Comments",
                    "Jumping to comment composer, adding/deleting comments, and filtering history");

                await pacer.ClickAsync(page.Locator("#jump-to-comment"), "Jumping focus to comment composer", waitForIdle: false);
                Assert.Equal("comment-text", await page.EvaluateAsync<string>("() => document.activeElement?.id || ''"));

                const string keptComment = "Gateway trace confirms upstream connection pool exhaustion.";
                const string deletedComment = "Temporary scratch note to delete.";
                await pacer.FillOrTypeAsync(page.Locator("#comment-text"), keptComment, "Writing diagnostic comment");
                await pacer.ClickAsync(page.Locator("#comment-add-button"), "Posting comment");
                await page.Locator(".timeline-entry-comment").Filter(new() { HasText = keptComment }).WaitForAsync();

                await pacer.FillOrTypeAsync(page.Locator("#comment-text"), deletedComment, "Writing disposable second comment");
                await pacer.ClickAsync(page.Locator("#comment-add-button"), "Posting second comment");
                var disposableCommentRow = page.Locator(".timeline-entry-comment").Filter(new() { HasText = deletedComment });
                await disposableCommentRow.WaitForAsync();
                await pacer.ClickAsync(
                    disposableCommentRow.Locator(".timeline-delete-comment-button"),
                    "Deleting disposable comment",
                    waitForIdle: false);
                await page.Locator("#confirmation-overlay:not([hidden])").WaitForAsync();
                await pacer.ClickAsync(page.Locator("#confirmation-confirm-button"), "Confirming comment deletion");
                Assert.Equal(0, await disposableCommentRow.CountAsync());

                await pacer.SelectByValueAsync(page.Locator("#timeline-filter"), "comments", "Filtering Timeline to Comments only", waitForIdle: false);
                Assert.Equal(0, await page.Locator(".timeline-entry-log").CountAsync());
                Assert.Equal(1, await page.Locator(".timeline-entry-comment").CountAsync());

                await pacer.SelectByValueAsync(page.Locator("#timeline-filter"), "changes", "Filtering Timeline to Changes only", waitForIdle: false);
                Assert.Equal(0, await page.Locator(".timeline-entry-comment").CountAsync());
                Assert.True(await page.Locator(".timeline-entry-log").CountAsync() > 0);
                Assert.DoesNotContain("Comment added", await page.Locator("#timeline-list").TextContentAsync());
                Assert.True(await QueryScalarInt64Async(
                    databasePath,
                    "SELECT COUNT(*) FROM TaskLogEntries le JOIN TaskLogTypes lt ON lt.Id = le.TaskLogTypeId WHERE lt.Code = 'COMMENT_ADDED';") > 0);

                await pacer.SelectByValueAsync(page.Locator("#timeline-filter"), "all", "Restoring All activity Timeline filter", waitForIdle: false);
                await pacer.NoteVerifiedAsync("Comments, audit log entries, and Timeline filters verified");

                // =========================================================================
                // CHAPTER 10: Triage Views Rail (Attention, Act now, Waiting & Ready)
                // =========================================================================
                await pacer.BeginChapterAsync(
                    10,
                    "Triage Views & Waiting State",
                    "Moving urgent/overdue work between Act now, Waiting, Attention, and Ready");

                await pacer.SelectByValueAsync(page.Locator("#task-list-switcher"), "ALL", "Restoring All lists scope");
                await OpenViewAsync(pacer, "attention", "Attention");
                Assert.Equal(1, await TaskRowShell(page, IncidentTaskTitle).CountAsync());

                await OpenViewAsync(pacer, "actnow", "Act now");
                Assert.Equal(1, await TaskRowShell(page, IncidentTaskTitle).CountAsync());
                await SelectTaskRowAsync(pacer, IncidentTaskTitle);

                await pacer.FillOrTypeAsync(page.Locator("#waiting-text"), "Draft wait", "Testing inline Clear on Waiting for");
                Assert.True(await page.Locator("#waiting-clear-button").IsVisibleAsync());
                await pacer.ClickAsync(page.Locator("#waiting-clear-button"), "Clearing draft waiting text", waitForIdle: false);
                Assert.Equal(string.Empty, await page.Locator("#waiting-text").InputValueAsync());

                await pacer.FillOrTypeAsync(page.Locator("#waiting-text"), "Vendor DBA pool patch", "Setting active Waiting target");
                await pacer.ClickAsync(page.Locator("#save-button"), "Saving waiting target from Act now");
                Assert.Equal("Waiting", await page.Locator("#task-list-title").TextContentAsync());

                await OpenViewAsync(pacer, "attention", "Attention");
                Assert.Equal(1, await TaskRowShell(page, IncidentTaskTitle).CountAsync());
                await OpenViewAsync(pacer, "actnow", "Act now");
                Assert.Equal(0, await TaskRowShell(page, IncidentTaskTitle).CountAsync());

                await OpenViewAsync(pacer, "waiting", "Waiting");
                await SelectTaskRowAsync(pacer, IncidentTaskTitle);
                await pacer.ClickAsync(page.Locator("#waiting-clear-button"), "Clearing waiting target from Waiting view", waitForIdle: false);
                await pacer.ClickAsync(page.Locator("#save-button"), "Saving resolved waiting state -> moves to Ready");
                Assert.Equal("Ready", await page.Locator("#task-list-title").TextContentAsync());
                await pacer.NoteVerifiedAsync("Attention vs Act now filtering and Waiting <-> Ready transitions verified");

                // =========================================================================
                // CHAPTER 11: Search (F3), Filters (Compact & Expanded) & Sort Controls
                // =========================================================================
                await pacer.BeginChapterAsync(
                    11,
                    "Search (F3), Filters & Sort",
                    "Searching via F3, filtering in Compact and Expanded layouts, and sorting");

                await OpenViewAsync(pacer, "all", "All");
                await pacer.PressShortcutAsync("F3", "Focusing task search input", waitForIdle: false);
                Assert.Equal("task-search", await page.EvaluateAsync<string>("() => document.activeElement?.id || ''"));

                await pacer.FillOrTypeAsync(page.Locator("#task-search"), "anna jensen", "Searching by Responsible person");
                Assert.Equal(1, await page.Locator("#task-list .task-row").CountAsync());
                await pacer.FillOrTypeAsync(page.Locator("#task-search"), string.Empty, "Clearing search text", humanTypeInWatch: false);
                Assert.Equal(3, await page.Locator("#task-list .task-row").CountAsync());

                await pacer.ClickAsync(page.Locator("#task-filter-button"), "Opening Compact Filters popover", waitForIdle: false);
                Assert.False(await page.Locator("#task-filter-popover").IsHiddenAsync());
                await pacer.SelectByValueAsync(page.Locator("#task-type-filter"), "ERROR", "Filtering Type = Error", waitForIdle: false);
                await pacer.SelectByValueAsync(page.Locator("#task-priority-filter"), "URGENT", "Filtering Priority = Urgent", waitForIdle: false);
                Assert.Equal("2", await page.Locator("#task-filter-count-badge").TextContentAsync());
                Assert.Equal(1, await page.Locator("#task-list .task-row").CountAsync());
                await pacer.ClickAsync(page.Locator("#task-filter-button"), "Closing Compact Filters popover", waitForIdle: false);

                await OpenSettingsSectionAsync(pacer, "appearance", "Switching Task filter layout to Expanded");
                await pacer.ClickAsync(
                    page.Locator("[data-preference-select='task-filter-layout'] .preference-choice[data-value='EXPANDED']"),
                    "Enabling Expanded inline filters");
                await CloseSettingsAsync(pacer);
                Assert.False(await page.Locator("#task-filter-popover").IsHiddenAsync());
                Assert.Equal("ERROR", await page.Locator("#task-type-filter").InputValueAsync());

                await OpenSettingsSectionAsync(pacer, "appearance", "Returning Task filter layout to Compact");
                await pacer.ClickAsync(
                    page.Locator("[data-preference-select='task-filter-layout'] .preference-choice[data-value='COMPACT']"),
                    "Restoring Compact filter popover");
                await CloseSettingsAsync(pacer);

                await pacer.ClickAsync(
                    page.Locator("#task-filter-chips [data-filter='task-type']"),
                    "Removing Type filter chip",
                    waitForIdle: false);
                await pacer.ClickAsync(
                    page.Locator("#task-filter-chips [data-filter='task-priority']"),
                    "Removing Priority filter chip",
                    waitForIdle: false);
                Assert.Equal("0", await page.Locator("#task-filter-count-badge").TextContentAsync());

                await pacer.SelectByValueAsync(page.Locator("#task-sort"), "TITLE_ASC", "Sorting by Title", waitForIdle: false);
                await pacer.ClickAsync(page.Locator("#task-sort-direction"), "Reversing sort direction", waitForIdle: false);
                await pacer.ClickAsync(page.Locator("#task-sort-direction"), "Restoring ascending sort direction", waitForIdle: false);
                await pacer.SelectByValueAsync(page.Locator("#task-sort"), "STATUS", "Sorting by Status order", waitForIdle: false);
                await pacer.SelectByValueAsync(page.Locator("#task-sort"), "ATTENTION", "Restoring default Triage order", waitForIdle: false);
                await pacer.NoteVerifiedAsync("F3 search, Compact/Expanded filter chips, and sort modes verified");

                // =========================================================================
                // CHAPTER 12: Starring, Row-Menu List Move, Bulk Selection & Undo
                // =========================================================================
                await pacer.BeginChapterAsync(
                    12,
                    "Stars, List Moves & Bulk Selection",
                    "Starring tasks, moving single and bulk selections between lists, and undoing");

                await OpenViewAsync(pacer, "active", "Active");
                await pacer.ClickAsync(
                    TaskRowShell(page, IncidentTaskTitle).Locator(".task-row-star-button"),
                    "Starring incident task");
                await OpenViewAsync(pacer, "starred", "Starred");
                Assert.Equal(1, await page.Locator("#task-list .task-row").CountAsync());

                await OpenViewAsync(pacer, "active", "Active");
                await pacer.ClickAsync(
                    TaskRowShell(page, LegacyScriptTaskTitle).Locator(".task-row-more"),
                    "Opening task row menu",
                    waitForIdle: false);
                await pacer.ClickAsync(
                    page.Locator("#task-action-menu [data-task-action='move-list']"),
                    "Choosing Move to list",
                    waitForIdle: false);
                await page.Locator("#task-list-move-overlay:not([hidden])").WaitForAsync();
                await pacer.SelectByLabelAsync(
                    page.Locator("#task-list-move-destination"),
                    SupportListName,
                    "Choosing Support destination list",
                    waitForIdle: false);
                await pacer.ClickAsync(page.Locator("#task-list-move-confirm"), "Confirming single-task list move");
                Assert.Equal(
                    SupportListName,
                    await TaskRowShell(page, LegacyScriptTaskTitle).Locator(".task-list-pill").TextContentAsync());

                await pacer.ClickAsync(page.Locator("#task-undo-button"), "Undoing single-task list move", force: true);
                Assert.Equal(
                    "Default list",
                    await TaskRowShell(page, LegacyScriptTaskTitle).Locator(".task-list-pill").TextContentAsync());

                await pacer.ClickAsync(page.Locator("#task-select-mode-button"), "Entering multi-task selection mode", waitForIdle: false);
                await pacer.CheckAsync(
                    TaskRowShell(page, LegacyScriptTaskTitle).Locator(".task-row-select"),
                    true,
                    "Selecting task for bulk move",
                    waitForIdle: false);
                await pacer.ClickAsync(page.Locator("#task-bulk-move-list"), "Opening bulk Move selected to list", waitForIdle: false);
                await pacer.SelectByLabelAsync(
                    page.Locator("#task-list-move-destination"),
                    SupportListName,
                    "Choosing Support list for bulk move",
                    waitForIdle: false);
                await pacer.ClickAsync(page.Locator("#task-list-move-confirm"), "Confirming bulk list move");
                Assert.Equal(
                    SupportListName,
                    await TaskRowShell(page, LegacyScriptTaskTitle).Locator(".task-list-pill").TextContentAsync());
                await pacer.ClickAsync(page.Locator("#task-undo-button"), "Undoing bulk list move", force: true);
                Assert.Equal(
                    "Default list",
                    await TaskRowShell(page, LegacyScriptTaskTitle).Locator(".task-list-pill").TextContentAsync());
                await pacer.NoteVerifiedAsync("Starred view, row/bulk list moves, and Undo verified");

                // =========================================================================
                // CHAPTER 13: Work Inventory Export Dialog & Copy as HTML/Markdown
                // =========================================================================
                await pacer.BeginChapterAsync(
                    13,
                    "Work Inventory Export & Copy",
                    "Testing presets, custom recipe columns, live preview, and Copy as HTML/Markdown");

                await InstallClipboardCaptureShimAsync(page);
                await pacer.ClickAsync(page.Locator("#task-export-button"), "Opening Export dialog");
                await page.Locator("#task-export-overlay:not([hidden])").WaitForAsync();

                await pacer.SelectByValueAsync(page.Locator("#task-export-preset"), "brief", "Previewing Brief list preset", waitForIdle: false);
                Assert.Contains("Title", await page.Locator("#task-export-included-fields").TextContentAsync());
                await pacer.SelectByValueAsync(page.Locator("#task-export-preset"), "full", "Selecting Full inventory preset (includes Checklist items)");

                await pacer.ClickAsync(page.Locator("#task-export-customize"), "Opening Customize recipe composer", waitForIdle: false);
                Assert.False(await page.Locator("#task-export-composer").IsHiddenAsync());
                var recipeSortButton = page.Locator("[data-task-export-sort-mode='RECIPE']");
                await recipeSortButton.FocusAsync();
                await pacer.PressShortcutAsync(
                    "Enter",
                    "Sorting export rows by recipe columns",
                    waitForIdle: false);
                Assert.Equal("true", await recipeSortButton.GetAttributeAsync("aria-pressed"));
                await page.WaitForFunctionAsync("() => document.querySelectorAll('#task-export-preview-table tbody tr').length >= 3");

                await pacer.ClickAsync(
                    page.Locator("#task-export-copy-html-button"),
                    "Copying formatted HTML + Markdown fallback table");
                await page.Locator("#task-export-overlay").WaitForAsync(new() { State = WaitForSelectorState.Hidden });

                using (var clipboardJson = JsonDocument.Parse(
                    await page.EvaluateAsync<string>("() => JSON.stringify(window.__showcaseClipboard)")))
                {
                    var copiedHtml = clipboardJson.RootElement.GetProperty("html").GetString() ?? string.Empty;
                    var copiedMarkdown = clipboardJson.RootElement.GetProperty("plainText").GetString() ?? string.Empty;
                    Assert.Contains("<table", copiedHtml);
                    Assert.Contains(IncidentTaskTitle, copiedHtml);
                    Assert.Contains(ReleaseTaskTitle, copiedMarkdown);
                    Assert.Contains("Run unit test suite", copiedMarkdown);
                    Assert.DoesNotContain("504 gateway timeout", copiedHtml);
                }
                await pacer.NoteVerifiedAsync("HTML & Markdown inventory tables built without leaking bodies/comments");

                // =========================================================================
                // CHAPTER 14: Lifecycle (F9 Complete, Read-Only Review, Lock Toggle, Reopen & Cancel)
                // =========================================================================
                await pacer.BeginChapterAsync(
                    14,
                    "Lifecycle & Read-Only Review",
                    "Completing via F9, verifying read-only details/image, toggling edit lock, reopening, and cancelling");

                await OpenViewAsync(pacer, "active", "Active");
                await SelectTaskRowAsync(pacer, IncidentTaskTitle);
                await pacer.PressShortcutAsync("F9", "Completing incident task via F9 (stays in Active with Undo toast)");
                Assert.Equal("Active", await page.Locator("#task-list-title").TextContentAsync());
                await page.Locator("#task-undo-toast:not([hidden])").WaitForAsync();
                Assert.Equal("Task completed", await page.Locator("#task-undo-message").TextContentAsync());
                await pacer.ClickAsync(page.Locator("#task-undo-button"), "Undoing completion immediately from toast", force: true);
                Assert.Equal(1, await TaskRowShell(page, IncidentTaskTitle).CountAsync());

                await SelectTaskRowAsync(pacer, IncidentTaskTitle);
                await pacer.PressShortcutAsync("F9", "Completing incident task via F9 again");
                await page.Locator("#task-undo-toast:not([hidden])").WaitForAsync();
                await OpenViewAsync(pacer, "completed", "Completed");
                await SelectTaskRowAsync(pacer, IncidentTaskTitle);
                Assert.Equal("Completed", await page.Locator("#task-list-title").TextContentAsync());
                Assert.Equal("Reopen", await page.Locator("#complete-button").TextContentAsync());
                Assert.True(await page.Locator("#task-read-only-details").IsVisibleAsync());
                await page.Locator("#task-read-only-details").GetByText("Platform Support").WaitForAsync();
                await page.WaitForFunctionAsync(
                    """
                    () => {
                      const directImg = document.querySelector('#task-read-only-body-content img[src^="app://image/"]');
                      const iframeImg = document.querySelector('#editor-host iframe')?.contentDocument?.querySelector('img[src^="app://image/"]');
                      const img = directImg || iframeImg;
                      return Boolean(img && img.complete && img.naturalWidth === 24);
                    }
                    """);

                await OpenSettingsSectionAsync(pacer, "task-details", "Testing Allow editing completed tasks toggle");
                await pacer.CheckAsync(page.Locator("#allow-editing-completed-tasks"), true, "Unlocking completed task editing");
                await CloseSettingsAsync(pacer);
                Assert.True(await page.Locator("#task-editable-details").IsVisibleAsync());

                await OpenSettingsSectionAsync(pacer, "task-details", "Re-locking completed tasks to read-only");
                await pacer.CheckAsync(page.Locator("#allow-editing-completed-tasks"), false, "Restoring read-only lock on completed tasks");
                await CloseSettingsAsync(pacer);
                Assert.True(await page.Locator("#task-read-only-details").IsVisibleAsync());

                await pacer.ClickAsync(page.Locator("#task-read-only-reopen-button"), "Reopening completed task back to Active");
                Assert.Equal("Active", await page.Locator("#task-list-title").TextContentAsync());
                Assert.Equal("Complete", await page.Locator("#complete-button").TextContentAsync());

                await SelectTaskRowAsync(pacer, LegacyScriptTaskTitle);
                await pacer.ClickAsync(page.Locator("#cancel-button"), "Cancelling legacy script task -> stays in Active with Undo toast");
                Assert.Equal("Active", await page.Locator("#task-list-title").TextContentAsync());
                await page.Locator("#task-undo-toast:not([hidden])").WaitForAsync();
                Assert.Equal("Task cancelled", await page.Locator("#task-undo-message").TextContentAsync());
                await OpenViewAsync(pacer, "all", "All");
                await SelectTaskRowAsync(pacer, LegacyScriptTaskTitle);
                Assert.Equal("Reopen", await page.Locator("#complete-button").TextContentAsync());
                await pacer.NoteVerifiedAsync("F9 Complete, Undo toast, read-only app://image/1, edit lock, Reopen, and Cancel verified");

                // =========================================================================
                // CHAPTER 15: Trash, Toast Undo, Restore, Permanent Delete & Empty Trash
                // =========================================================================
                await pacer.BeginChapterAsync(
                    15,
                    "Reversible Trash & Cleanup",
                    "Trashing with toast Undo, moving cancelled work to Trash, restoring, and emptying Trash");

                await OpenViewAsync(pacer, "active", "Active");
                await pacer.ClickAsync(
                    TaskRowShell(page, ReleaseTaskTitle).Locator(".task-row-more"),
                    "Opening row menu to move task to Trash",
                    waitForIdle: false);
                if (await page.Locator("#task-action-menu [data-task-action='complete']").CountAsync() > 0)
                {
                    Assert.Equal(
                        "F9",
                        await page.Locator("#task-action-menu [data-task-action='complete'] kbd").TextContentAsync());
                }
                await pacer.ClickAsync(page.Locator("#task-action-menu [data-task-action='trash']"), "Moving task to Trash");
                await page.Locator("#task-undo-toast:not([hidden])").WaitForAsync();
                await pacer.ClickAsync(page.Locator("#task-undo-button"), "Restoring task immediately from Undo toast", force: true);
                Assert.Equal(1, await TaskRowShell(page, ReleaseTaskTitle).CountAsync());

                const string disposableCancelled = "Obsolete duplicate ticket";
                const string disposableSweep = "Temporary sweep note";
                await CreateTaskInListAsync(pacer, disposableCancelled, "Default list", useShortcuts: false);
                await pacer.ClickAsync(page.Locator("#cancel-button"), "Cancelling duplicate ticket");
                await page.Locator("#task-undo-toast:not([hidden])").WaitForAsync();
                Assert.Equal("Task cancelled", await page.Locator("#task-undo-message").TextContentAsync());

                // Open All view where 2 cancelled tasks exist (LegacyScriptTaskTitle and disposableCancelled).
                await OpenViewAsync(pacer, "all", "All");
                Assert.Equal("All", await page.Locator("#task-list-title").TextContentAsync());
                await pacer.ClickAsync(page.Locator("#task-view-overflow-button"), "Opening All view More actions menu", waitForIdle: false);
                await pacer.ClickAsync(
                    page.Locator("#task-view-move-cancelled"),
                    "Moving all cancelled tasks to Trash",
                    waitForIdle: false);
                await page.Locator("#confirmation-overlay:not([hidden])").WaitForAsync();
                await pacer.ClickAsync(page.Locator("#confirmation-confirm-button"), "Confirming move of cancelled tasks to Trash");

                await CreateTaskInListAsync(pacer, disposableSweep, "Default list", useShortcuts: false);
                await pacer.ClickAsync(
                    TaskRowShell(page, disposableSweep).Locator(".task-row-more"),
                    "Opening row menu on sweep note",
                    waitForIdle: false);
                await pacer.ClickAsync(page.Locator("#task-action-menu [data-task-action='trash']"), "Moving sweep note to Trash");

                await OpenViewAsync(pacer, "trash", "Trash");
                Assert.Equal(3, await page.Locator("#task-list .task-row").CountAsync());
                await SelectTaskRowAsync(pacer, LegacyScriptTaskTitle);
                await pacer.ClickAsync(page.Locator("#task-read-only-reopen-button"), "Restoring legacy script task from Trash");

                await OpenViewAsync(pacer, "trash", "Trash");
                Assert.Equal(2, await page.Locator("#task-list .task-row").CountAsync());
                await pacer.ClickAsync(page.Locator("#task-select-mode-button"), "Selecting one trashed task for permanent delete", waitForIdle: false);
                await pacer.CheckAsync(
                    TaskRowShell(page, disposableCancelled).Locator(".task-row-select"),
                    true,
                    "Checking obsolete duplicate ticket",
                    waitForIdle: false);
                await pacer.ClickAsync(
                    page.Locator("#task-bulk-delete-permanently"),
                    "Deleting selected task permanently",
                    waitForIdle: false);
                await page.Locator("#confirmation-overlay:not([hidden])").WaitForAsync();
                await pacer.ClickAsync(page.Locator("#confirmation-confirm-button"), "Confirming permanent deletion");
                Assert.Equal(1, await page.Locator("#task-list .task-row").CountAsync());

                await pacer.ClickAsync(page.Locator("#task-view-overflow-button"), "Opening Trash More menu", waitForIdle: false);
                await pacer.ClickAsync(page.Locator("#trash-empty-button"), "Choosing Empty Trash", waitForIdle: false);
                await page.Locator("#confirmation-overlay:not([hidden])").WaitForAsync();
                await pacer.ClickAsync(page.Locator("#confirmation-confirm-button"), "Confirming Empty Trash");
                await page.Locator("#task-list .empty-list").WaitForAsync();
                Assert.Contains("Trash is empty", await page.Locator("#task-list").TextContentAsync());
                await pacer.NoteVerifiedAsync("Trash undo, restore, permanent delete, and Empty Trash verified");

                // =========================================================================
                // CHAPTER 16: Personalization (Dark Mode, Fonts, Layouts, Colors), Help (F1) & Shutdown
                // =========================================================================
                await pacer.BeginChapterAsync(
                    16,
                    "Personalization, Help (F1) & Shutdown",
                    "Testing Dark theme, font & layout options, color reset, offline Help (F1), and clean exit");

                await OpenViewAsync(pacer, "active", "Active");
                await OpenSettingsSectionAsync(pacer, "appearance", "Customizing Appearance (Dark mode, font size, layout)");
                await pacer.ClickAsync(
                    page.Locator("[data-preference-select='color-scheme'] .preference-choice[data-value='DARK']"),
                    "Switching color scheme to Dark");
                Assert.True(await page.EvaluateAsync<bool>("() => document.documentElement.classList.contains('theme-dark')"));

                await pacer.ClickAsync(
                    page.Locator("[data-preference-select='font-size'] .preference-choice[data-value='LARGE']"),
                    "Testing Large (18px) interface font size");
                await pacer.ClickAsync(
                    page.Locator("[data-preference-select='font-size'] .preference-choice[data-value='STANDARD']"),
                    "Restoring Standard (16px) interface font size");

                await pacer.ClickAsync(
                    page.Locator("[data-preference-select='layout-mode'] .preference-choice[data-value='STACKED']"),
                    "Testing Stacked task layout");
                Assert.True(await page.EvaluateAsync<bool>("() => document.documentElement.classList.contains('layout-mode-stacked')"));
                await pacer.ClickAsync(
                    page.Locator("[data-preference-select='layout-mode'] .preference-choice[data-value='AUTO']"),
                    "Restoring Auto side-by-side task layout");

                await pacer.ClickAsync(
                    page.Locator("[data-preference-section='data-values']"),
                    "Opening Data & values lookup settings",
                    waitForIdle: false);
                await pacer.ClickAsync(
                    page.Locator("#lookup-reset-all-colors-button"),
                    "Testing Reset all colors confirmation (Cancel)",
                    waitForIdle: false);
                await page.Locator("#confirmation-overlay:not([hidden])").WaitForAsync();
                await pacer.ClickAsync(page.Locator("#confirmation-cancel-button"), "Cancelling color reset", waitForIdle: false);

                await pacer.ClickAsync(
                    page.Locator("#lookup-reset-all-colors-button"),
                    "Resetting standard lookup badge colors",
                    waitForIdle: false);
                await page.Locator("#confirmation-overlay:not([hidden])").WaitForAsync();
                await pacer.ClickAsync(page.Locator("#confirmation-confirm-button"), "Confirming Reset all colors");
                await page.WaitForFunctionAsync(
                    "() => document.querySelector('#lookup-reset-all-colors-status')?.textContent === 'All standard colors restored.'");
                await CloseSettingsAsync(pacer);

                await pacer.PressShortcutAsync("F1", "Opening offline Help guides", waitForIdle: false);
                await page.Locator("#help-overlay:not([hidden])").WaitForAsync();
                await page.Locator("#help-content .help-document h1").WaitForAsync();
                Assert.Equal("Use OKF Todo Day to Day", await page.Locator("#help-content .help-document h1").TextContentAsync());

                var timelineAnchor = page.Locator("#help-content a[href='#timeline-and-comments']");
                await pacer.ClickAsync(timelineAnchor, "Following in-guide #timeline-and-comments anchor", waitForIdle: false);
                Assert.Equal(
                    "timeline-and-comments",
                    await page.EvaluateAsync<string>("() => document.activeElement?.id || ''"));

                await pacer.ClickAsync(
                    page.Locator("[data-help-topic='okf-layer']"),
                    "Checking live runtime paths in OKF layer guide",
                    waitForIdle: false);
                await page.WaitForFunctionAsync(
                    "expectedDb => document.querySelector('#help-content')?.textContent?.includes(expectedDb) === true",
                    databasePath);
                Assert.DoesNotContain("{{OKF_TODO_", await page.Locator("#help-content").TextContentAsync());

                await pacer.ClickAsync(
                    page.Locator("[data-help-topic='mcp-server']"),
                    "Checking live MCP server configuration guide in Dark mode",
                    waitForIdle: false);
                await page.WaitForFunctionAsync(
                    "() => document.querySelector('#help-content')?.textContent?.includes('\"mcpServers\"') === true");
                Assert.DoesNotContain("{{OKF_TODO_", await page.Locator("#help-content").TextContentAsync());

                await pacer.PressShortcutAsync("Escape", "Closing Help dialog with Escape", waitForIdle: false);
                await page.Locator("#help-overlay").WaitForAsync(new() { State = WaitForSelectorState.Hidden });

                Assert.Equal(
                    "https://github.com/dalby-md/Okf-Todo",
                    await page.Locator(".app-brand-link").Nth(0).GetAttributeAsync("href"),
                    ignoreCase: true);
                Assert.Equal(
                    "https://dalby.md",
                    (await page.Locator(".app-brand-link").Nth(1).GetAttributeAsync("href"))?.TrimEnd('/'),
                    ignoreCase: true);

                Assert.True(
                    browserErrors.IsEmpty,
                    "Unexpected console/page/HTTP errors during GUI showcase:\n" + string.Join(Environment.NewLine, browserErrors));

                await pacer.FinishTourAsync("All 16 GUI use-case chapters verified (0 console or HTTP errors).");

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
                Assert.True(File.Exists(preferencesPath), $"Expected isolated preferences file at {preferencesPath}.");

                using (var isolatedPrefsDoc = JsonDocument.Parse(await File.ReadAllTextAsync(preferencesPath)))
                {
                    if (isolatedPrefsDoc.RootElement.TryGetProperty("colorScheme", out var isolatedScheme))
                    {
                        // Installed build supports --preferences-path: personal preferences must remain untouched.
                        Assert.Equal("DARK", isolatedScheme.GetString());
                        Assert.True(isolatedPrefsDoc.RootElement.TryGetProperty("windowIsMaximized", out _));
                        if (personalPreferencesBefore is not null)
                        {
                            var personalPreferencesAfter = await File.ReadAllBytesAsync(personalPreferencesPath);
                            Assert.Equal(personalPreferencesBefore, personalPreferencesAfter);
                        }
                    }
                    else if (File.Exists(personalPreferencesPath))
                    {
                        // Installed build predates --preferences-path (e.g. v1.0.5): verify persistence, then restore snapshot.
                        using var fallbackPrefsDoc = JsonDocument.Parse(await File.ReadAllTextAsync(personalPreferencesPath));
                        Assert.Equal("DARK", fallbackPrefsDoc.RootElement.GetProperty("colorScheme").GetString());
                        Assert.True(fallbackPrefsDoc.RootElement.TryGetProperty("windowIsMaximized", out _));
                        if (personalPreferencesBefore is not null)
                        {
                            await File.WriteAllBytesAsync(personalPreferencesPath, personalPreferencesBefore);
                            Assert.Equal(personalPreferencesBefore, await File.ReadAllBytesAsync(personalPreferencesPath));
                        }
                        else
                        {
                            File.Delete(personalPreferencesPath);
                        }
                    }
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
                        // WebView2 normally exits via CloseMainWindow before CDP teardown.
                    }
                }

                playwright?.Dispose();

                if (appProcess is { HasExited: false })
                {
                    try
                    {
                        appProcess.Kill(entireProcessTree: true);
                    }
                    catch
                    {
                        try
                        {
                            appProcess.Kill();
                        }
                        catch
                        {
                            // Process or WebView2 child already exited during teardown.
                        }
                    }

                    try
                    {
                        await appProcess.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(10));
                    }
                    catch
                    {
                        // Ignore teardown wait timeout.
                    }
                }

                appProcess?.Dispose();
                SqliteConnection.ClearAllPools();
                DeleteDirectoryWithRetry(testRoot);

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

    private static ILocator TaskListManagerRow(IPage page, string listName) =>
        page.Locator(".task-list-manager-row").Filter(new() { HasText = listName });

    private static ILocator TaskRowShell(IPage page, string title) =>
        page.Locator(".task-row-shell").Filter(new() { HasText = title });

    private static ILocator TaskRow(IPage page, string title) =>
        page.Locator("#task-list .task-row").Filter(new() { HasText = title });

    private static async Task CreateTaskInListAsync(
        DesktopGuiPacer pacer,
        string title,
        string listName,
        bool useShortcuts)
    {
        var page = pacer.Page;
        if (useShortcuts)
        {
            await pacer.PressShortcutAsync("F2", $"Opening New task dialog for '{title}'", waitForIdle: false);
        }
        else
        {
            await pacer.ClickAsync(page.Locator("#new-task-button"), $"Opening New task dialog for '{title}'", waitForIdle: false);
        }

        await page.Locator("#new-task-overlay:not([hidden])").WaitForAsync();
        await pacer.FillOrTypeAsync(page.Locator("#new-task-title-input"), title, $"Typing task title '{title}'");

        if (await page.Locator("#new-task-list-field").IsVisibleAsync())
        {
            await pacer.SelectByLabelAsync(
                page.Locator("#new-task-list-select"),
                listName,
                $"Assigning task to '{listName}'",
                waitForIdle: false);
        }

        if (useShortcuts)
        {
            await pacer.PressShortcutAsync("F8", $"Creating task '{title}' via F8");
        }
        else
        {
            await pacer.ClickAsync(page.Locator("#new-task-save-button"), $"Creating task '{title}'");
        }

        await page.Locator("#new-task-overlay").WaitForAsync(new() { State = WaitForSelectorState.Hidden });
        await pacer.WaitForAppIdleAsync();
        Assert.Equal("Saved", await page.Locator("#save-status").TextContentAsync());
    }

    private static async Task SelectTaskRowAsync(DesktopGuiPacer pacer, string title)
    {
        await pacer.ClickAsync(TaskRow(pacer.Page, title), $"Opening task '{title}'");
        Assert.Equal(title, await pacer.Page.Locator("#task-title").InputValueAsync());
    }

    private static async Task OpenViewAsync(DesktopGuiPacer pacer, string viewCode, string expectedHeading)
    {
        var button = pacer.Page.Locator($".task-view-rail-button[data-task-view='{viewCode}']");
        var description = $"Switching view to {expectedHeading}";
        if (await button.IsVisibleAsync())
            await pacer.ClickAsync(button, description);
        else
            await pacer.SelectByValueAsync(pacer.Page.Locator("#task-view"), viewCode, description);
        Assert.Equal(expectedHeading, await pacer.Page.Locator("#task-list-title").TextContentAsync());
    }

    private static async Task OpenSettingsSectionAsync(DesktopGuiPacer pacer, string sectionCode, string description)
    {
        await pacer.ClickAsync(pacer.Page.Locator("#settings-button"), description, waitForIdle: false);
        await pacer.Page.Locator("#settings-overlay:not([hidden])").WaitForAsync();
        await pacer.ClickAsync(
            pacer.Page.Locator($"[data-preference-section='{sectionCode}']"),
            $"Selecting Settings -> {sectionCode}",
            waitForIdle: false);
    }

    private static async Task CloseSettingsAsync(DesktopGuiPacer pacer)
    {
        await pacer.ClickAsync(pacer.Page.Locator("#settings-close-button"), "Closing Settings", waitForIdle: false);
        await pacer.Page.Locator("#settings-overlay").WaitForAsync(new() { State = WaitForSelectorState.Hidden });
        await pacer.WaitForAppIdleAsync();
    }

    private static async Task NormalizeBaselinePreferencesInOpenSettingsAsync(DesktopGuiPacer pacer)
    {
        var page = pacer.Page;
        await pacer.ClickAsync(
            page.Locator("[data-preference-section='general']"),
            "Ensuring clean baseline preferences (HTML editor, warning dialog)",
            waitForIdle: false);
        await pacer.ClickAsync(
            page.Locator("[data-preference-select='editor-mode'] .preference-choice[data-value='HTML']"),
            "Setting baseline editor mode to HTML");

        var unsavedAskChoice = page.Locator("[data-preference-select='unsaved-changes-action'] .preference-choice[data-value='ASK']");
        if (await unsavedAskChoice.CountAsync() > 0)
        {
            await pacer.ClickAsync(unsavedAskChoice, "Setting baseline unsaved-changes behavior to Show warning dialog");
        }

        await pacer.ClickAsync(
            page.Locator("[data-preference-section='appearance']"),
            "Ensuring Light / Standard / Auto / Compact appearance baseline",
            waitForIdle: false);
        await pacer.ClickAsync(
            page.Locator("[data-preference-select='color-scheme'] .preference-choice[data-value='LIGHT']"),
            "Setting baseline color scheme to Light");
        await pacer.ClickAsync(
            page.Locator("[data-preference-select='font-size'] .preference-choice[data-value='STANDARD']"),
            "Setting baseline font size to Standard");
        await pacer.ClickAsync(
            page.Locator("[data-preference-select='layout-mode'] .preference-choice[data-value='AUTO']"),
            "Setting baseline layout mode to Auto");
        await pacer.ClickAsync(
            page.Locator("[data-preference-select='task-filter-layout'] .preference-choice[data-value='COMPACT']"),
            "Setting baseline task filter layout to Compact");

        await pacer.ClickAsync(
            page.Locator("[data-preference-section='task-details']"),
            "Ensuring finished-task edit locks start enabled",
            waitForIdle: false);
        await pacer.CheckAsync(page.Locator("#allow-editing-completed-tasks"), false, "Locking completed tasks by default");
        await pacer.CheckAsync(page.Locator("#allow-editing-cancelled-tasks"), false, "Locking cancelled tasks by default");
    }

    private static Task InstallClipboardCaptureShimAsync(IPage page) =>
        page.EvaluateAsync(
            """
            () => {
              window.__showcaseClipboard = null;
              class ShowcaseClipboardItem {
                constructor(items) {
                  this.items = items;
                }
              }
              Object.defineProperty(window, 'ClipboardItem', {
                configurable: true,
                value: ShowcaseClipboardItem
              });
              Object.defineProperty(navigator, 'clipboard', {
                configurable: true,
                value: {
                  async writeText(text) {
                    window.__showcaseClipboard = { plainText: text };
                  },
                  async write(items) {
                    const first = items[0];
                    window.__showcaseClipboard = {
                      html: await first.items['text/html'].text(),
                      plainText: await first.items['text/plain'].text()
                    };
                  }
                }
              });
            }
            """);

    private static async Task AssertSecondGuiBlockedAndOkfCommandAllowedAsync(
        InstalledProduct product,
        string databasePath,
        string testRoot)
    {
        var blockedPrefsDir = Path.Combine(testRoot, "blocked-second-gui-prefs");
        var blockedPrefsPath = Path.Combine(blockedPrefsDir, "prefs.json");
        using (var secondGui = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = product.ApplicationPath,
                WorkingDirectory = product.RootPath,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                ArgumentList = { "--database-path", databasePath, "--preferences-path", blockedPrefsPath }
            }
        })
        {
            Assert.True(secondGui.Start());
            var stdoutTask = secondGui.StandardOutput.ReadToEndAsync();
            var stderrTask = secondGui.StandardError.ReadToEndAsync();
            await secondGui.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(10));
            var output = (await stdoutTask) + (await stderrTask);
            Assert.Equal(0, secondGui.ExitCode);
            Assert.DoesNotContain("Static UI is ready at", output, StringComparison.Ordinal);
            Assert.False(Directory.Exists(blockedPrefsDir));
        }

        using (var okfCli = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = product.ApplicationPath,
                WorkingDirectory = product.RootPath,
                UseShellExecute = false,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                ArgumentList = { "--okf-command", "--okf-database-path", databasePath }
            }
        })
        {
            Assert.True(okfCli.Start());
            await okfCli.StandardInput.WriteLineAsync("{\"messageId\":\"showcase-cli-1\",\"type\":\"lookup.settings.get\",\"payload\":{}}");
            okfCli.StandardInput.Close();
            var cliJson = await okfCli.StandardOutput.ReadToEndAsync();
            await okfCli.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(15));
            Assert.True(okfCli.ExitCode == 0, $"--okf-command exited with {okfCli.ExitCode}: {cliJson}");
            using var cliDoc = JsonDocument.Parse(cliJson);
            Assert.True(cliDoc.RootElement.GetProperty("ok").GetBoolean(), cliJson);
        }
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
                    $"Installed Okf-Todo.exe exited with code 0x{appProcess.ExitCode:X8} before WebView2 CDP was ready.");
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
                // WebView2 remote debugging listener is still initializing.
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

    private static async Task<long> QueryScalarInt64Async(
        string databasePath,
        string sql,
        params (string Name, object Value)[] parameters)
    {
        await using var connection = new SqliteConnection($"Data Source={databasePath};Mode=ReadOnly;Pooling=False");
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        foreach (var (name, value) in parameters)
        {
            command.Parameters.AddWithValue(name, value);
        }

        var result = await command.ExecuteScalarAsync();
        return Convert.ToInt64(result);
    }

    private static async Task<string> QueryScalarStringAsync(
        string databasePath,
        string sql,
        params (string Name, object Value)[] parameters)
    {
        await using var connection = new SqliteConnection($"Data Source={databasePath};Mode=ReadOnly;Pooling=False");
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        foreach (var (name, value) in parameters)
        {
            command.Parameters.AddWithValue(name, value);
        }

        var result = await command.ExecuteScalarAsync();
        return Convert.ToString(result) ?? string.Empty;
    }

    private static int ReserveLoopbackPort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    private static void DeleteDirectoryWithRetry(string path)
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
