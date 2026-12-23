using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net.Http;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using OkfTodo.TestSupport;

namespace OkfTodo.InstalledContractTests;

[Collection("Installed desktop")]
public sealed class InstalledDesktopSmokeCases
{
    [Fact]
    [Trait("Category", "DesktopSmoke")]
    public async Task InstalledDesktopApp_OpensVisiblePhotinoWindowLoadsWebView2UiAndEnforcesSingleInstance()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        using (var session = new DesktopTestSession())
        {
            var product = InstalledProduct.Load();
            var databasePath = session.DatabasePath;
            var logLines = new ConcurrentQueue<string>();
            var uiLoadingTcs = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
            Process? appProcess = null;

            try
            {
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
                appProcess = session.Start(product.ApplicationPath, onOutput, enableDebugging: true);
                appProcess.BeginOutputReadLine();
                appProcess.BeginErrorReadLine();

                var exitedTask = appProcess.WaitForExitAsync();
                var completed = await Task.WhenAny(uiLoadingTcs.Task, exitedTask, Task.Delay(TimeSpan.FromSeconds(45)));
                if (completed == exitedTask)
                {
                    Assert.Fail(
                        $"Installed Okf-Todo.exe exited prematurely with code 0x{appProcess.ExitCode:X8}.\n"
                        + string.Join(Environment.NewLine, logLines));
                }

                Assert.Same(uiLoadingTcs.Task, completed);
                session.VerifyStorage();
                Assert.Contains(
                    logLines,
                    line => line.Contains("Static UI is ready at http://localhost:", StringComparison.Ordinal));

                var cdpPort = await session.WaitForDebugPortAsync(appProcess);
                await WaitForVisibleWindowAndLoadedPageAsync(appProcess, cdpPort);

                // Confirm a second desktop launch against the same database exits immediately without starting a UI server.
                using (var secondGui = session.Start(product.ApplicationPath, secondInstance: true))
                {
                    var secondStdoutTask = secondGui.StandardOutput.ReadToEndAsync();
                    var secondStderrTask = secondGui.StandardError.ReadToEndAsync();
                    await secondGui.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(10));
                    var secondOutput = (await secondStdoutTask) + (await secondStderrTask);
                    Assert.Equal(0, secondGui.ExitCode);
                    Assert.False(Directory.Exists(session.SecondPreferencesDirectory));
                    Assert.DoesNotContain("Static UI is ready at", secondOutput, StringComparison.Ordinal);
                }

                Assert.True(File.Exists(databasePath), "Expected installed desktop startup to initialize its SQLite database.");
            }
            finally
            {
                if (appProcess is { HasExited: false })
                {
                    appProcess.Kill(entireProcessTree: true);
                    await appProcess.WaitForExitAsync();
                }

                appProcess?.Dispose();
                SqliteConnection.ClearAllPools();
            }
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

}
