using System.Diagnostics;
using OkfTodo.TestSupport;
using System.Reflection.PortableExecutable;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using Photino.Okf_Todo;
using Photino.Okf_Todo.Data;
using Photino.Okf_Todo.Services;

namespace Okf_Todo.Tests;

[Collection(DesktopSingleInstanceCollection.Name)]
public sealed class OkfCommandProcessTests
{
    private const string ApplicationPathVariable = "OKF_TODO_TEST_APPLICATION_PATH";
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    [Fact]
    public void WindowsApplicationExecutable_UsesGuiSubsystem()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        var applicationPath = GetWindowsApplicationPath();
        using var stream = File.OpenRead(applicationPath);
        using var reader = new PEReader(stream);

        Assert.Equal(Subsystem.WindowsGui, reader.PEHeaders.PEHeader?.Subsystem);
    }

    [Fact]
    public async Task OkfCommandMode_WritesJsonToStdoutLogsToStderrAndBypassesDesktopMutex()
    {
        var testDirectory = CreateTestDirectory();
        var databasePath = Path.Combine(testDirectory, "okf-command.db");

        try
        {
            // Exercise the lock for this disposable database without reserving the user's app lock.
            await using var databaseMutex = await NamedMutexLease.AcquireAsync(Program.GetSingleInstanceMutexName(databasePath));

            var request = JsonSerializer.Serialize(new
            {
                messageId = "process-create",
                type = "task.create",
                payload = new
                {
                    title = "Created through process command",
                    taskTypeCode = "REQUEST",
                    body = "",
                    bodyFormatCode = "HTML",
                    taskPriorityCode = "NORMAL",
                    taskSourceCode = (string?)null,
                    sourceReference = (string?)null,
                    sourceUrl = (string?)null,
                    deadline = (DateTime?)null
                }
            }, JsonOptions);

            var result = await RunCommandAsync(databasePath, request);

            Assert.Equal(0, result.ExitCode);
            Assert.Contains("Executing command from the OKF command adapter", result.StandardError);

            using var response = JsonDocument.Parse(result.StandardOutput);
            Assert.True(response.RootElement.GetProperty("ok").GetBoolean());
            Assert.Equal("process-create", response.RootElement.GetProperty("messageId").GetString());
            var taskId = response.RootElement.GetProperty("payload").GetProperty("id").GetInt32();

            await using var connection = new SqliteConnection(
                DatabasePathProvider.CreateConnectionString(databasePath, pooling: false));
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = """
                SELECT COUNT(*)
                FROM TaskLogEntries AS log
                INNER JOIN TaskLogTypes AS type ON type.Id = log.TaskLogTypeId
                WHERE log.TaskId = $taskId AND type.Code = $logTypeCode;
                """;
            command.Parameters.AddWithValue("$taskId", taskId);
            command.Parameters.AddWithValue("$logTypeCode", TaskLogTypeCodes.TaskCreated);

            Assert.Equal(1L, Convert.ToInt64(await command.ExecuteScalarAsync()));
        }
        finally
        {
            DeleteTestDirectory(testDirectory);
        }
    }

    [Fact]
    public async Task OkfCommandMode_ReturnsOneForApplicationErrors()
    {
        var testDirectory = CreateTestDirectory();
        var databasePath = Path.Combine(testDirectory, "okf-command-error.db");

        try
        {
            var request = JsonSerializer.Serialize(new
            {
                messageId = "process-invalid",
                type = "task.create",
                payload = new
                {
                    title = "",
                    taskTypeCode = "REQUEST",
                    body = "",
                    bodyFormatCode = "HTML",
                    taskPriorityCode = "NORMAL",
                    taskSourceCode = (string?)null,
                    sourceReference = (string?)null,
                    sourceUrl = (string?)null,
                    deadline = (DateTime?)null
                }
            }, JsonOptions);

            var result = await RunCommandAsync(databasePath, request);

            Assert.Equal(1, result.ExitCode);
            using var response = JsonDocument.Parse(result.StandardOutput);
            Assert.False(response.RootElement.GetProperty("ok").GetBoolean());
            Assert.Equal(
                "ValidationFailed",
                response.RootElement.GetProperty("error").GetProperty("code").GetString());
        }
        finally
        {
            DeleteTestDirectory(testDirectory);
        }
    }

    [Fact]
    public async Task OkfCommandMode_ReturnsTwoWhenStandardInputIsEmpty()
    {
        var testDirectory = CreateTestDirectory();
        var databasePath = Path.Combine(testDirectory, "okf-command-empty.db");

        try
        {
            var result = await RunCommandAsync(databasePath, string.Empty);

            Assert.Equal(2, result.ExitCode);
            Assert.True(string.IsNullOrWhiteSpace(result.StandardOutput));
            Assert.Contains("requires one JSON command on standard input", result.StandardError);
        }
        finally
        {
            DeleteTestDirectory(testDirectory);
        }
    }

    [Fact]
    public async Task OkfCommandMode_SupportsCaseInsensitiveUnicodeSearchWhileDatabaseScopedMutexIsHeld()
    {
        var testDirectory = CreateTestDirectory();
        var databasePath = Path.Combine(testDirectory, "okf-command-search.db");

        try
        {
            var scopedMutexName = Program.GetSingleInstanceMutexName(databasePath);
            await using var mutex = await NamedMutexLease.AcquireAsync(scopedMutexName);

            var createRequest = JsonSerializer.Serialize(new
            {
                messageId = "create-danish",
                type = "task.create",
                payload = new
                {
                    title = "Gennemgå Årsrapport med Søren",
                    taskTypeCode = "REQUEST",
                    body = "Tjek Ændringslog",
                    bodyFormatCode = "MARKDOWN",
                    taskPriorityCode = "NORMAL",
                    taskSourceCode = (string?)null,
                    sourceReference = "ÅR-2026",
                    sourceUrl = (string?)null,
                    deadline = (DateTime?)null
                }
            }, JsonOptions);

            var createResult = await RunCommandAsync(databasePath, createRequest);
            Assert.Equal(0, createResult.ExitCode);

            var searchRequest = JsonSerializer.Serialize(new
            {
                messageId = "list-danish",
                type = "task.list",
                payload = new
                {
                    view = "active",
                    search = "årsrapport med søren"
                }
            }, JsonOptions);

            var searchResult = await RunCommandAsync(databasePath, searchRequest);
            Assert.Equal(0, searchResult.ExitCode);
            using var response = JsonDocument.Parse(searchResult.StandardOutput);
            Assert.True(response.RootElement.GetProperty("ok").GetBoolean());
            var matched = Assert.Single(response.RootElement.GetProperty("payload").EnumerateArray());
            Assert.Equal("Gennemgå Årsrapport med Søren", matched.GetProperty("title").GetString());
        }
        finally
        {
            DeleteTestDirectory(testDirectory);
        }
    }

    private static async Task<CommandProcessResult> RunCommandAsync(string databasePath, string standardInput)
    {
        var applicationPath = OperatingSystem.IsWindows()
            ? GetWindowsApplicationPath()
            : Path.Combine(AppContext.BaseDirectory, "Okf-Todo.dll");
        Assert.True(File.Exists(applicationPath), $"Application was not found at {applicationPath}.");

        var startInfo = new ProcessStartInfo
        {
            FileName = OperatingSystem.IsWindows() ? applicationPath : "dotnet",
            WorkingDirectory = AppContext.BaseDirectory,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        if (!OperatingSystem.IsWindows())
        {
            startInfo.ArgumentList.Add(applicationPath);
        }

        startInfo.ArgumentList.Add("--okf-command");
        startInfo.ArgumentList.Add("--okf-database-path");
        startInfo.ArgumentList.Add(databasePath);
        startInfo.ArgumentList.Add("--preferences-path");
        startInfo.ArgumentList.Add(Path.ChangeExtension(databasePath, ".preferences.json"));

        var result = await TestProcess.RunAsync(startInfo, TimeSpan.FromSeconds(30), standardInput);
        return new CommandProcessResult(result.ExitCode, result.Stdout, result.Stderr);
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

    private static string CreateTestDirectory()
    {
        var path = Path.Combine(Path.GetTempPath(), "Okf-Todo.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        return path;
    }

    private static void DeleteTestDirectory(string path)
    {
        SqliteConnection.ClearAllPools();
        TestDirectory.Delete(path);
    }

    [Fact]
    public async Task NamedMutexLease_ReportsContentionAndReleasesBeforeDisposalCompletes()
    {
        var name = $"OkfTodo.Tests.{Guid.NewGuid():N}";
        await using (await NamedMutexLease.AcquireAsync(name))
        {
            var error = await Assert.ThrowsAsync<TimeoutException>(
                () => NamedMutexLease.AcquireAsync(name, TimeSpan.Zero));
            Assert.Contains(name, error.Message);
        }

        await using var next = await NamedMutexLease.AcquireAsync(name, TimeSpan.Zero);
    }

    private sealed class NamedMutexLease : IAsyncDisposable
    {
        private readonly TaskCompletionSource release = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly Task owner;

        private NamedMutexLease(string name, TimeSpan timeout, TaskCompletionSource ready)
        {
            // A mutex must be released by the same thread that acquired it.
            owner = Task.Factory.StartNew(() =>
            {
                using var mutex = new Mutex(false, name);
                if (!mutex.WaitOne(timeout))
                    throw new TimeoutException($"Could not acquire test mutex {name}.");

                try
                {
                    ready.SetResult();
                    release.Task.GetAwaiter().GetResult();
                }
                finally
                {
                    mutex.ReleaseMutex();
                }
            }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
        }

        public static async Task<NamedMutexLease> AcquireAsync(string name, TimeSpan? wait = null)
        {
            Assert.NotEqual(Program.DefaultSingleInstanceMutexName, name);
            var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var lease = new NamedMutexLease(name, wait ?? TimeSpan.FromSeconds(5), ready);
            try
            {
                var first = await Task.WhenAny(ready.Task, lease.owner).WaitAsync(TimeSpan.FromSeconds(15));
                await first;
                return lease;
            }
            catch
            {
                // A late owner must still get the signal even if startup timed out.
                lease.release.TrySetResult();
                throw;
            }
        }

        public async ValueTask DisposeAsync()
        {
            release.TrySetResult();
            await owner.WaitAsync(TimeSpan.FromSeconds(5));
        }
    }

    private sealed record CommandProcessResult(
        int ExitCode,
        string StandardOutput,
        string StandardError);
}
