using System.Diagnostics;
using System.Text;
using Microsoft.Data.Sqlite;

namespace Okf_Todo.Tests;

/// <summary>
/// Starts the real desktop app, as a user would, against a throwaway database, and checks that it
/// gets as far as serving its UI and opening the window. Versions 1.0.3 and 1.0.4 closed during
/// startup (the static file server threw before any window opened), and no other test starts the
/// app without --mcp or --okf-command, so none of them noticed.
/// </summary>
[Collection(DesktopSingleInstanceCollection.Name)]
public sealed class DesktopStartupSmokeTests
{
    private const string ApplicationPathVariable = "OKF_TODO_TEST_APPLICATION_PATH";
    private const string SingleInstanceMutexName = "OkfTodoSingleInstance";
    private const string DesktopSmokeRunnerSemaphoreName = "OkfTodoDesktopSmokeTestRunner";
    private const string UiReadyMessage = "Static UI is ready at";
    private static readonly TimeSpan StartupTimeout = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan WindowGracePeriod = TimeSpan.FromSeconds(3);

    [Fact]
    [Trait("Category", "DesktopSmoke")]
    public async Task DesktopApp_StartsServesItsUiAndKeepsRunning()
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
        // Simulate an open personal OKF Todo window when none is running, proving that isolated
        // --database-path desktop windows do not collide with the default OkfTodoSingleInstance mutex.
        // Win32 Mutex ownership has thread affinity, so acquire and release it on one dedicated thread.
        using var simulatedPersonalMutex = new DedicatedThreadMutexLease(SingleInstanceMutexName);

        var applicationPath = GetWindowsApplicationPath();
        var testDirectory = Path.Combine(Path.GetTempPath(), "Okf-Todo.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(testDirectory);
        var databasePath = Path.Combine(testDirectory, "desktop-smoke.db");
        var preferencesPath = Path.Combine(testDirectory, "desktop-preferences.json");
        var output = new StringBuilder();
        var uiReady = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Process? process = null;

        try
        {
            var startInfo = new ProcessStartInfo
            {
                FileName = applicationPath,
                WorkingDirectory = Path.GetDirectoryName(applicationPath)!,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            startInfo.ArgumentList.Add("--database-path");
            startInfo.ArgumentList.Add(databasePath);
            startInfo.ArgumentList.Add("--preferences-path");
            startInfo.ArgumentList.Add(preferencesPath);

            process = new Process { StartInfo = startInfo };
            DataReceivedEventHandler collect = (_, line) =>
            {
                if (line.Data is null)
                {
                    return;
                }

                lock (output)
                {
                    output.AppendLine(line.Data);
                }

                if (line.Data.Contains(UiReadyMessage, StringComparison.Ordinal))
                {
                    uiReady.TrySetResult();
                }
            };
            process.OutputDataReceived += collect;
            process.ErrorDataReceived += collect;

            Assert.True(process.Start());
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();

            var exited = process.WaitForExitAsync();
            var first = await Task.WhenAny(uiReady.Task, exited, Task.Delay(StartupTimeout));
            if (first == exited)
            {
                Assert.Fail($"OKF Todo exited with code 0x{process.ExitCode:X8} before its UI was ready.\n{Snapshot(output)}");
            }

            if (first != uiReady.Task)
            {
                Assert.Fail($"OKF Todo did not report \"{UiReadyMessage}\" within {StartupTimeout.TotalSeconds} seconds.\n{Snapshot(output)}");
            }

            // The window is created after the UI server is ready; a crash there ends the process too.
            if (await Task.WhenAny(exited, Task.Delay(WindowGracePeriod)) == exited)
            {
                Assert.Fail($"OKF Todo exited with code 0x{process.ExitCode:X8} while opening its window.\n{Snapshot(output)}");
            }
        }
        finally
        {
            if (process is { HasExited: false })
            {
                process.Kill(entireProcessTree: true);
                await process.WaitForExitAsync();
            }

            process?.Dispose();
            SqliteConnection.ClearAllPools();
            DeleteTestDirectory(testDirectory);
        }
        }
        finally
        {
            runnerSemaphore.Release();
        }
    }

    private static string GetWindowsApplicationPath()
    {
        var configuredPath = Environment.GetEnvironmentVariable(ApplicationPathVariable);
        var applicationPath = string.IsNullOrWhiteSpace(configuredPath)
            ? Path.Combine(AppContext.BaseDirectory, "Okf-Todo.exe")
            : Path.GetFullPath(configuredPath);
        Assert.True(
            File.Exists(applicationPath),
            $"Windows application executable was not found at {applicationPath}.");
        return applicationPath;
    }

    private static string Snapshot(StringBuilder output)
    {
        lock (output)
        {
            return output.ToString();
        }
    }

    private static void DeleteTestDirectory(string path)
    {
        // WebView2 can hold files briefly after its process tree is killed.
        for (var attempt = 1; attempt <= 5 && Directory.Exists(path); attempt++)
        {
            try
            {
                Directory.Delete(path, recursive: true);
            }
            catch (IOException) when (attempt < 5)
            {
                Thread.Sleep(500);
            }
            catch (UnauthorizedAccessException) when (attempt < 5)
            {
                Thread.Sleep(500);
            }
        }
    }

    private sealed class DedicatedThreadMutexLease : IDisposable
    {
        private readonly ManualResetEventSlim _release = new(false);
        private readonly Thread _thread;

        public DedicatedThreadMutexLease(string mutexName)
        {
            using var ready = new ManualResetEventSlim(false);
            _thread = new Thread(() =>
            {
                Mutex? mutex = null;
                var ownsMutex = false;
                try
                {
                    mutex = new Mutex(true, mutexName, out ownsMutex);
                }
                catch
                {
                    ownsMutex = false;
                }

                ready.Set();
                if (ownsMutex && mutex is not null)
                {
                    _release.Wait();
                    mutex.ReleaseMutex();
                }

                mutex?.Dispose();
            })
            {
                IsBackground = true,
                Name = "Simulated personal OkfTodoSingleInstance holder"
            };
            _thread.Start();
            ready.Wait();
        }

        public void Dispose()
        {
            _release.Set();
            _thread.Join(TimeSpan.FromSeconds(5));
            _release.Dispose();
        }
    }
}

/// <summary>
/// Tests that start the app process or hold the desktop single-instance mutex run one at a time,
/// so one test's mutex never makes another test's app exit early.
/// </summary>
[CollectionDefinition(Name)]
public sealed class DesktopSingleInstanceCollection
{
    public const string Name = "Desktop single-instance mutex";
}
