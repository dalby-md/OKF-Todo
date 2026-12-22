using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace OkfTodo.InstalledContractTests;

public sealed class InstalledDesktopSmokeCases
{
    private const string DesktopSingleInstanceMutexName = "OkfTodoSingleInstance";
    private const string DesktopSmokeRunnerSemaphoreName = "OkfTodoDesktopSmokeTestRunner";

    [Fact]
    [Trait("Category", "DesktopSmoke")]
    public async Task InstalledDesktopApp_OpensVisiblePhotinoWindowLoadsWebView2UiAndEnforcesSingleInstance()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        using var runnerSemaphore = new Semaphore(1, 1, DesktopSmokeRunnerSemaphoreName);
        var acquiredRunnerLock = runnerSemaphore.WaitOne(TimeSpan.FromSeconds(120));
        Assert.True(acquiredRunnerLock, "Timed out waiting for another DesktopSmoke test to finish.");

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
                $"desktop-smoke-{Guid.NewGuid():N}");
            var databasePath = Path.Combine(testRoot, "installed-desktop-smoke.db");
            // Startup can record a daily backup before the window closes.
            var preferencesPath = Path.Combine(testRoot, "app-preferences.json");
            var webViewProfilePath = Path.Combine(testRoot, "webview2-profile");
            Directory.CreateDirectory(testRoot);
            Directory.CreateDirectory(webViewProfilePath);

            var cdpPort = ReserveLoopbackPort();
            var logLines = new ConcurrentQueue<string>();
            var uiLoadingTcs = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
            Process? appProcess = null;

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
                        ? " (An open personal OKF Todo window is holding OkfTodoSingleInstance, and the currently installed build predates per-database mutex scoping.)"
                        : string.Empty;
                    Assert.Fail(
                        $"Installed Okf-Todo.exe exited prematurely with code 0x{appProcess.ExitCode:X8}{hint}.\n"
                        + string.Join(Environment.NewLine, logLines));
                }

                Assert.Same(uiLoadingTcs.Task, completed);
                Assert.Contains(
                    logLines,
                    line => line.Contains("Static UI is ready at http://localhost:", StringComparison.Ordinal));

                await WaitForVisibleWindowAndLoadedPageAsync(appProcess, cdpPort);

                // Confirm a second desktop launch against the same database exits immediately without starting a UI server.
                using (var secondGui = new Process
                {
                    StartInfo = new ProcessStartInfo
                    {
                        FileName = product.ApplicationPath,
                        WorkingDirectory = product.RootPath,
                        UseShellExecute = false,
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        ArgumentList = { "--database-path", databasePath, "--preferences-path", preferencesPath }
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
                }

                Assert.True(File.Exists(databasePath), "Expected installed desktop startup to initialize its SQLite database.");
            }
            finally
            {
                // Terminate without triggering WindowClosing so older installed versions without
                // --preferences-path never overwrite %LOCALAPPDATA%\Okf-Todo\app-preferences.json.
                if (appProcess is { HasExited: false })
                {
                    appProcess.Kill(entireProcessTree: true);
                    await appProcess.WaitForExitAsync();
                }

                appProcess?.Dispose();
                SqliteConnection.ClearAllPools();
                DeleteDirectoryWithRetry(testRoot);

                if (personalPreferencesBefore is not null)
                {
                    var personalPreferencesAfter = await File.ReadAllBytesAsync(personalPreferencesPath);
                    Assert.Equal(personalPreferencesBefore, personalPreferencesAfter);
                }
            }
        }
        finally
        {
            runnerSemaphore.Release();
        }
    }

    private static async Task WaitForVisibleWindowAndLoadedPageAsync(Process appProcess, int cdpPort)
    {
        using var httpClient = new HttpClient { Timeout = TimeSpan.FromSeconds(2) };
        var targetsUrl = $"http://127.0.0.1:{cdpPort}/json/list";
        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(30);

        while (DateTime.UtcNow < deadline)
        {
            if (appProcess.HasExited)
            {
                throw new InvalidOperationException(
                    $"Installed Okf-Todo.exe exited with code 0x{appProcess.ExitCode:X8} while opening its window.");
            }

            appProcess.Refresh();
            var hasVisibleWindow = appProcess.MainWindowHandle != IntPtr.Zero;

            if (hasVisibleWindow)
            {
                try
                {
                    using var response = await httpClient.GetAsync(targetsUrl);
                    if (response.IsSuccessStatusCode)
                    {
                        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
                        foreach (var target in json.RootElement.EnumerateArray())
                        {
                            var type = target.TryGetProperty("type", out var t) ? t.GetString() : null;
                            var url = target.TryGetProperty("url", out var u) ? u.GetString() : null;
                            var title = target.TryGetProperty("title", out var ti) ? ti.GetString() : null;
                            if (string.Equals(type, "page", StringComparison.OrdinalIgnoreCase)
                                && url?.Contains("/index.html", StringComparison.OrdinalIgnoreCase) == true
                                && string.Equals(title, "OKF Todo", StringComparison.Ordinal))
                            {
                                return;
                            }
                        }
                    }
                }
                catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException)
                {
                    // WebView2 remote debugging listener is still coming online.
                }
            }

            await Task.Delay(200);
        }

        throw new TimeoutException(
            "Installed Okf-Todo.exe did not expose a visible Photino window with WebView2 loaded at index.html within 30 seconds.");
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
