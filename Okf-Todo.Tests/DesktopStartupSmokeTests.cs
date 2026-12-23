using System.Diagnostics;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.Data.Sqlite;
using OkfTodo.TestSupport;
using Photino.Okf_Todo;

namespace Okf_Todo.Tests;

/// <summary>
/// Verify that the desktop app can start while another database is in use.
/// </summary>
[Collection(DesktopSingleInstanceCollection.Name)]
public sealed class DesktopStartupSmokeTests
{
    private const string ApplicationPathVariable = "OKF_TODO_TEST_APPLICATION_PATH";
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
            var applicationPath = GetWindowsApplicationPath();
            using var other = new DesktopTestSession();
            var otherLock = Program.GetSingleInstanceMutexName(other.DatabasePath);
            Assert.NotEqual(Program.DefaultSingleInstanceMutexName, otherLock);
            using var openWindow = new Mutex(false, otherLock, out var created);
            Assert.True(created);
            using var session = new DesktopTestSession();
            var output = new StringBuilder();
            var uiReady = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            Process? process = null;

            try
            {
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
                process = session.Start(applicationPath, collect);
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

                await SaveInOtherWorkspaceAsync(other);
                session.VerifyStorage();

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
            }
        }
        finally
        {
            runnerSemaphore.Release();
        }
    }

    private static async Task SaveInOtherWorkspaceAsync(DesktopTestSession other)
    {
        static SqliteConnection Open(string path)
        {
            var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Pooling = false }.ToString());
            connection.Open();
            return connection;
        }

        using var db = Open(other.DatabasePath);
        using var write = db.CreateCommand();
        write.CommandText = "PRAGMA journal_mode=WAL; CREATE TABLE Tasks (Title TEXT); INSERT INTO Tasks VALUES ('Concurrent edit');";
        await write.ExecuteNonQueryAsync();
        var preferences = JsonNode.Parse(await File.ReadAllTextAsync(other.PreferencesPath))!.AsObject();
        preferences["colorScheme"] = "DARK";
        await File.WriteAllTextAsync(other.PreferencesPath, preferences.ToJsonString());

        using var backup = Open(Path.Combine(other.BackupDirectory, "okf-todo-latest.db"));
        db.BackupDatabase(backup);
        using var read = backup.CreateCommand();
        read.CommandText = "SELECT Title FROM Tasks";
        Assert.Equal("Concurrent edit", await read.ExecuteScalarAsync());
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
}

[CollectionDefinition(Name)]
public sealed class DesktopSingleInstanceCollection
{
    public const string Name = "Desktop single-instance mutex";
}
