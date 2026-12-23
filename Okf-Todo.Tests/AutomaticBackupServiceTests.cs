using System.Text.Json;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Photino.Okf_Todo.Bridge;
using Photino.Okf_Todo.Data;
using Photino.Okf_Todo.Services;

namespace Okf_Todo.Tests;

public sealed class AutomaticBackupServiceTests
{
    [Fact]
    public async Task GetStatusAsync_DefaultsToEnabled14DaysAndDatabaseSiblingBackupsFolder()
    {
        using var harness = await AutomaticBackupTestHarness.CreateAsync(
            new DateTimeOffset(2026, 12, 21, 9, 30, 0, TimeSpan.FromHours(1)));

        await using var scope = harness.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<AutomaticBackupService>();

        var status = await service.GetStatusAsync();

        var expectedDefaultFolder = Path.Combine(harness.RootDirectory, "Backups");
        Assert.True(status.Enabled);
        Assert.False(status.IsCustomDirectory);
        Assert.Equal(expectedDefaultFolder, status.EffectiveDirectory);
        Assert.Equal(expectedDefaultFolder, status.DefaultDirectory);
        Assert.Equal(14, status.RetentionCount);
        Assert.Equal([7, 14, 30], status.RetentionOptions);
        Assert.Null(status.LastBackupAtUtc);
        Assert.Null(status.LastBackupFileName);
        Assert.Null(status.LastError);
        Assert.False(status.Cancelled);
    }

    [Fact]
    public async Task RunScheduledCheckAsync_SkipsEmptyDatabase_ThenCreatesPortableValidatedDailySnapshotOnceTasksExist()
    {
        using var harness = await AutomaticBackupTestHarness.CreateAsync(
            new DateTimeOffset(2026, 12, 21, 10, 0, 0, TimeSpan.FromHours(1)));

        // 1. Brand-new empty database does not write an empty backup file before user creates any work.
        await using (var emptyScope = harness.Services.CreateAsyncScope())
        {
            var service = emptyScope.ServiceProvider.GetRequiredService<AutomaticBackupService>();
            var emptyResult = await service.RunScheduledCheckAsync();

            Assert.Equal(AutomaticBackupRunOutcome.Skipped, emptyResult.Outcome);
            Assert.False(Directory.Exists(Path.Combine(harness.RootDirectory, "Backups")));
        }

        // 2. Add a task with rich owned records (checklist, comment, tag, attachment).
        await using (var seedScope = harness.Services.CreateAsyncScope())
        {
            var taskService = seedScope.ServiceProvider.GetRequiredService<TaskService>();
            var checklistService = seedScope.ServiceProvider.GetRequiredService<TaskChecklistService>();
            var attachmentService = seedScope.ServiceProvider.GetRequiredService<TaskAttachmentService>();

            var created = await taskService.CreateAsync(
                new TaskSaveRequest(
                    null,
                    "Investigate backup portability",
                    "INVESTIGATION",
                    "<p>Daily snapshot verification</p>",
                    "HTML",
                    "URGENT",
                    "EMAIL",
                    "INC-9001",
                    null,
                    null,
                    Tags: ["backup", "sqlite"]),
                CancellationToken.None);

            await checklistService.CreateAsync(
                new TaskChecklistCreateRequest(created.Id, "Verify journal_mode is DELETE"),
                CancellationToken.None);
            await taskService.AddCommentAsync(
                new TaskCommentCreateRequest(created.Id, "Snapshot must remain readable offline."),
                CancellationToken.None);
            await attachmentService.CreateAsync(
                new TaskAttachmentCreateRequest(
                    created.Id,
                    "diag.txt",
                    "text/plain",
                    Convert.ToBase64String("backup-payload"u8),
                    "Diagnostic sample"),
                CancellationToken.None);
        }

        // 3. Scheduled check writes okf-todo-daily-2026-12-21.db as a portable DELETE-journal SQLite database.
        string createdBackupPath;
        await using (var backupScope = harness.Services.CreateAsyncScope())
        {
            var service = backupScope.ServiceProvider.GetRequiredService<AutomaticBackupService>();
            var runResult = await service.RunScheduledCheckAsync();

            Assert.Equal(AutomaticBackupRunOutcome.Created, runResult.Outcome);
            Assert.NotNull(runResult.FilePath);
            createdBackupPath = runResult.FilePath!;
            Assert.Equal("okf-todo-daily-2026-12-21.db", Path.GetFileName(createdBackupPath));
            Assert.True(File.Exists(createdBackupPath));

            var status = await service.GetStatusAsync();
            Assert.Equal("okf-todo-daily-2026-12-21.db", status.LastBackupFileName);
            Assert.Equal(harness.TimeProvider.GetUtcNow(), status.LastBackupAtUtc);
            Assert.Null(status.LastError);
        }

        await using var verifyConnection = new SqliteConnection(
            $"Data Source={createdBackupPath};Mode=ReadOnly;Pooling=False");
        await verifyConnection.OpenAsync();

        await using var journalCmd = verifyConnection.CreateCommand();
        journalCmd.CommandText = "PRAGMA journal_mode;";
        Assert.Equal("delete", Convert.ToString(await journalCmd.ExecuteScalarAsync())?.ToLowerInvariant());

        await using var countCmd = verifyConnection.CreateCommand();
        countCmd.CommandText = """
            SELECT
                (SELECT COUNT(*) FROM TaskItems WHERE Title = 'Investigate backup portability')
                || '|' || (SELECT COUNT(*) FROM TaskChecklistItems)
                || '|' || (SELECT COUNT(*) FROM TaskComments)
                || '|' || (SELECT COUNT(*) FROM TaskAttachments WHERE FileName = 'diag.txt')
                || '|' || (SELECT COUNT(*) FROM TaskTaskTags);
            """;
        Assert.Equal("1|1|1|1|2", Convert.ToString(await countCmd.ExecuteScalarAsync()));
    }

    [Fact]
    public async Task RunScheduledCheckAsync_PreservesImmutableSameDaySnapshot_SkipsIdleDays_AndDetectsExternalSqliteWrites()
    {
        using var harness = await AutomaticBackupTestHarness.CreateAsync(
            new DateTimeOffset(2026, 12, 21, 8, 15, 0, TimeSpan.FromHours(1)));

        int taskId;
        await using (var scope = harness.Services.CreateAsyncScope())
        {
            var taskService = scope.ServiceProvider.GetRequiredService<TaskService>();
            var created = await taskService.CreateAsync(
                new TaskSaveRequest(null, "Morning baseline title", "REQUEST", "Initial", "MARKDOWN", "NORMAL", null, null, null, null),
                CancellationToken.None);
            taskId = created.Id;

            var firstRun = await scope.ServiceProvider.GetRequiredService<AutomaticBackupService>().RunScheduledCheckAsync();
            Assert.Equal(AutomaticBackupRunOutcome.Created, firstRun.Outcome);
        }

        var day1Path = Path.Combine(harness.RootDirectory, "Backups", "okf-todo-daily-2026-12-21.db");
        var morningBytes = await File.ReadAllBytesAsync(day1Path);

        // Mutate the task later the same afternoon; same-day daily file MUST NOT be overwritten.
        harness.TimeProvider.Advance(TimeSpan.FromHours(6));
        await using (var afternoonScope = harness.Services.CreateAsyncScope())
        {
            var taskService = afternoonScope.ServiceProvider.GetRequiredService<TaskService>();
            await taskService.UpdateAsync(
                new TaskSaveRequest(taskId, "Afternoon edited title", "REQUEST", "Edited", "MARKDOWN", "URGENT", null, null, null, null),
                CancellationToken.None);

            var secondSameDayRun = await afternoonScope.ServiceProvider
                .GetRequiredService<AutomaticBackupService>()
                .RunScheduledCheckAsync();
            Assert.Equal(AutomaticBackupRunOutcome.Skipped, secondSameDayRun.Outcome);
        }

        Assert.Equal(morningBytes, await File.ReadAllBytesAsync(day1Path));

        // Next morning (2026-12-22): yesterday afternoon's edit differs from the 2026-12-21 morning fingerprint,
        // so 2026-12-22 gets a new daily snapshot.
        harness.TimeProvider.SetLocalTime(new DateTimeOffset(2026, 12, 22, 8, 30, 0, TimeSpan.FromHours(1)));
        await using (var day2Scope = harness.Services.CreateAsyncScope())
        {
            var day2Run = await day2Scope.ServiceProvider
                .GetRequiredService<AutomaticBackupService>()
                .RunScheduledCheckAsync();
            Assert.Equal(AutomaticBackupRunOutcome.Created, day2Run.Outcome);
            Assert.Equal("okf-todo-daily-2026-12-22.db", Path.GetFileName(day2Run.FilePath));
        }

        // Day 3 (2026-12-23) with ZERO edits: skipped cleanly, no redundant copy created.
        harness.TimeProvider.SetLocalTime(new DateTimeOffset(2026, 12, 23, 8, 30, 0, TimeSpan.FromHours(1)));
        await using (var day3IdleScope = harness.Services.CreateAsyncScope())
        {
            var day3IdleRun = await day3IdleScope.ServiceProvider
                .GetRequiredService<AutomaticBackupService>()
                .RunScheduledCheckAsync();
            Assert.Equal(AutomaticBackupRunOutcome.Skipped, day3IdleRun.Outcome);
            Assert.False(File.Exists(Path.Combine(harness.RootDirectory, "Backups", "okf-todo-daily-2026-12-23.db")));
        }

        // Simulate an external headless --mcp / --okf-command / SQLite mutation on 2026-12-23:
        await using (var externalConn = new SqliteConnection(
            DatabasePathProvider.CreateConnectionString(harness.DatabasePath, pooling: false)))
        {
            await externalConn.OpenAsync();
            await using var updateCmd = externalConn.CreateCommand();
            updateCmd.CommandText = "UPDATE TaskItems SET UpdatedAt = '2026-12-23T11:00:00.0000000Z' WHERE Id = $id;";
            updateCmd.Parameters.AddWithValue("$id", taskId);
            await updateCmd.ExecuteNonQueryAsync();
        }

        await using (var day3AfterMcpScope = harness.Services.CreateAsyncScope())
        {
            var day3AfterMcpRun = await day3AfterMcpScope.ServiceProvider
                .GetRequiredService<AutomaticBackupService>()
                .RunScheduledCheckAsync();
            Assert.Equal(AutomaticBackupRunOutcome.Created, day3AfterMcpRun.Outcome);
            Assert.True(File.Exists(Path.Combine(harness.RootDirectory, "Backups", "okf-todo-daily-2026-12-23.db")));
        }
    }

    [Fact]
    public async Task PruneOldDailyBackups_KeepsConfiguredCount_AndNeverDeletesLatestManualOrUserFiles()
    {
        using var harness = await AutomaticBackupTestHarness.CreateAsync(
            new DateTimeOffset(2026, 12, 25, 9, 0, 0, TimeSpan.FromHours(1)));

        var backupDir = Path.Combine(harness.RootDirectory, "Backups");
        Directory.CreateDirectory(backupDir);

        for (var day = 1; day <= 20; day++)
        {
            await File.WriteAllTextAsync(
                Path.Combine(backupDir, $"okf-todo-daily-2026-12-{day:D2}.db"),
                $"daily-{day}");
        }

        var latestPath = Path.Combine(backupDir, AutomaticBackupService.LatestFileName);
        var manualBackupPath = Path.Combine(backupDir, "okf-todo-backup-20261201-0915.db");
        var safetyBackupPath = Path.Combine(backupDir, "okf-todo-safety-20261201-091500.db");
        var userNotePath = Path.Combine(backupDir, "keep-my-notes.txt");
        await File.WriteAllTextAsync(latestPath, "latest");
        await File.WriteAllTextAsync(manualBackupPath, "manual");
        await File.WriteAllTextAsync(safetyBackupPath, "safety");
        await File.WriteAllTextAsync(userNotePath, "notes");

        await using (var scope = harness.Services.CreateAsyncScope())
        {
            var taskService = scope.ServiceProvider.GetRequiredService<TaskService>();
            await taskService.CreateAsync(
                new TaskSaveRequest(null, "Trigger daily snapshot", "NOTE", null, "MARKDOWN", "NORMAL", null, null, null, null),
                CancellationToken.None);

            var autoBackupService = scope.ServiceProvider.GetRequiredService<AutomaticBackupService>();
            var created = await autoBackupService.RunScheduledCheckAsync();
            Assert.Equal(AutomaticBackupRunOutcome.Created, created.Outcome);

            // Default retention is 14: 2026-12-25 plus 2026-12-08..2026-12-20 = 14 daily files.
            var remainingDaily = Directory.GetFiles(backupDir, "okf-todo-daily-*.db")
                .Select(Path.GetFileName)
                .OrderBy(name => name, StringComparer.Ordinal)
                .ToArray();
            Assert.Equal(14, remainingDaily.Length);
            Assert.Equal("okf-todo-daily-2026-12-08.db", remainingDaily[0]);
            Assert.Equal("okf-todo-daily-2026-12-25.db", remainingDaily[^1]);

            // Lowering retention to 7 immediately prunes older daily snapshots while preserving non-daily files.
            var updatedStatus = await autoBackupService.UpdateSettingsAsync(
                new AutomaticBackupSettingsSaveRequest(Enabled: true, RetentionCount: 7));
            Assert.Equal(7, updatedStatus.RetentionCount);

            var remainingAfter7 = Directory.GetFiles(backupDir, "okf-todo-daily-*.db")
                .Select(Path.GetFileName)
                .OrderBy(name => name, StringComparer.Ordinal)
                .ToArray();
            Assert.Equal(7, remainingAfter7.Length);
            Assert.Equal("okf-todo-daily-2026-12-15.db", remainingAfter7[0]);
            Assert.Equal("okf-todo-daily-2026-12-25.db", remainingAfter7[^1]);

            // Invalid retention counts fail validation cleanly.
            foreach (var invalidCount in new[] { 0, -5, 5, 15, 60 })
            {
                var ex = await Assert.ThrowsAsync<ValidationException>(() =>
                    autoBackupService.UpdateSettingsAsync(
                        new AutomaticBackupSettingsSaveRequest(RetentionCount: invalidCount)));
                Assert.Equal("retentionCount", ex.Field);
            }
        }

        Assert.True(File.Exists(latestPath));
        Assert.True(File.Exists(manualBackupPath));
        Assert.True(File.Exists(safetyBackupPath));
        Assert.True(File.Exists(userNotePath));
    }

    [Fact]
    public async Task RunCloseSnapshotIfDirtyAsync_WritesLatestOnlyWhenDirty_AndSkipsWhenCleanOrDisabled()
    {
        using var harness = await AutomaticBackupTestHarness.CreateAsync(
            new DateTimeOffset(2026, 12, 21, 11, 0, 0, TimeSpan.FromHours(1)));

        int taskId;
        await using (var scope = harness.Services.CreateAsyncScope())
        {
            var taskService = scope.ServiceProvider.GetRequiredService<TaskService>();
            var created = await taskService.CreateAsync(
                new TaskSaveRequest(null, "Initial task before close", "REQUEST", null, "MARKDOWN", "NORMAL", null, null, null, null),
                CancellationToken.None);
            taskId = created.Id;

            var autoBackup = scope.ServiceProvider.GetRequiredService<AutomaticBackupService>();
            Assert.Equal(AutomaticBackupRunOutcome.Created, (await autoBackup.RunScheduledCheckAsync()).Outcome);

            // Clean close immediately after daily snapshot writes nothing.
            var cleanClose = await autoBackup.RunCloseSnapshotIfDirtyAsync();
            Assert.Equal(AutomaticBackupRunOutcome.Skipped, cleanClose.Outcome);
            Assert.False(File.Exists(Path.Combine(harness.RootDirectory, "Backups", AutomaticBackupService.LatestFileName)));
        }

        Task CheckSnapshotAsync() => DesktopBackupChecks.AssertCurrentAsync(
            harness.DatabasePath, harness.PreferencesPath, Path.Combine(harness.RootDirectory, "Backups"), expectedCount: 1);
        await CheckSnapshotAsync();

        // Mutate during session, then close -> writes okf-todo-latest.db containing the mutation while daily stays untouched.
        harness.TimeProvider.Advance(TimeSpan.FromHours(3));
        var latestPath = Path.Combine(harness.RootDirectory, "Backups", AutomaticBackupService.LatestFileName);
        await using (var dirtyScope = harness.Services.CreateAsyncScope())
        {
            var taskService = dirtyScope.ServiceProvider.GetRequiredService<TaskService>();
            await taskService.CompleteAsync(taskId, CancellationToken.None);

            var autoBackup = dirtyScope.ServiceProvider.GetRequiredService<AutomaticBackupService>();
            // The daily backup still has the right count, but predates completion.
            await Assert.ThrowsAsync<Xunit.Sdk.EqualException>(CheckSnapshotAsync);
            var dirtyClose = await autoBackup.RunCloseSnapshotIfDirtyAsync();
            Assert.Equal(AutomaticBackupRunOutcome.Created, dirtyClose.Outcome);
            Assert.Equal(latestPath, dirtyClose.FilePath);
            Assert.True(File.Exists(latestPath));
            await CheckSnapshotAsync();

            // Subsequent close without further edits skips writing again.
            Assert.Equal(AutomaticBackupRunOutcome.Skipped, (await autoBackup.RunCloseSnapshotIfDirtyAsync()).Outcome);

            // Turn automatic backups off, mutate again, and verify close backup stays skipped.
            await autoBackup.UpdateSettingsAsync(new AutomaticBackupSettingsSaveRequest(Enabled: false));
            await taskService.ReopenAsync(taskId, CancellationToken.None);
            var latestWriteBeforeDisabledClose = File.GetLastWriteTimeUtc(latestPath);
            Assert.Equal(AutomaticBackupRunOutcome.Skipped, (await autoBackup.RunCloseSnapshotIfDirtyAsync()).Outcome);
            Assert.Equal(latestWriteBeforeDisabledClose, File.GetLastWriteTimeUtc(latestPath));
        }

        // Verify okf-todo-latest.db actually captured the COMPLETED state before backups were turned off.
        await using var latestConn = new SqliteConnection($"Data Source={latestPath};Mode=ReadOnly;Pooling=False");
        await latestConn.OpenAsync();
        await using var statusCmd = latestConn.CreateCommand();
        statusCmd.CommandText = """
            SELECT ts.Code
            FROM TaskItems t
            JOIN TaskStatuses ts ON ts.Id = t.TaskStatusId
            WHERE t.Id = $id;
            """;
        statusCmd.Parameters.AddWithValue("$id", taskId);
        Assert.Equal("COMPLETED", Convert.ToString(await statusCmd.ExecuteScalarAsync()));
    }

    [Fact]
    public async Task ChooseDirectoryAsync_ValidatesCustomFolder_SeedsSnapshot_UpdatesRestoreInitialFolder_AndResetsToDefault()
    {
        using var harness = await AutomaticBackupTestHarness.CreateAsync(
            new DateTimeOffset(2026, 12, 21, 14, 0, 0, TimeSpan.FromHours(1)));

        var customCloudLikeDir = Path.Combine(harness.RootDirectory, "OneDriveSimulated", "OkfTodoBackups");
        Directory.CreateDirectory(customCloudLikeDir);

        await using (var scope = harness.Services.CreateAsyncScope())
        {
            var taskService = scope.ServiceProvider.GetRequiredService<TaskService>();
            await taskService.CreateAsync(
                new TaskSaveRequest(null, "Task synced to custom backup folder", "NOTE", null, "MARKDOWN", "NORMAL", null, null, null, null),
                CancellationToken.None);

            var autoBackup = scope.ServiceProvider.GetRequiredService<AutomaticBackupService>();

            // 1. Cancelled folder dialog keeps default directory.
            harness.DirectoryPicker.NextDirectory = null;
            var cancelledStatus = await autoBackup.ChooseDirectoryAsync();
            Assert.True(cancelledStatus.Cancelled);
            Assert.False(cancelledStatus.IsCustomDirectory);

            // 2. Non-existent directory via bridge returns ValidationFailed.
            harness.DirectoryPicker.NextDirectory = Path.Combine(harness.RootDirectory, "DoesNotExistFolder");
            var bridge = scope.ServiceProvider.GetRequiredService<BridgeMessageHandler>();
            var badResponseJson = await bridge.HandleAsync(
                """{"messageId":"bad-dir","type":"database.autoBackup.chooseDirectory","payload":{}}""");
            using (var badDoc = JsonDocument.Parse(badResponseJson))
            {
                Assert.False(badDoc.RootElement.GetProperty("ok").GetBoolean());
                Assert.Equal("ValidationFailed", badDoc.RootElement.GetProperty("error").GetProperty("code").GetString());
            }

            // 3. Valid custom directory saves preference and immediately writes today's daily snapshot into the new folder.
            harness.DirectoryPicker.NextDirectory = customCloudLikeDir;
            var customStatus = await autoBackup.ChooseDirectoryAsync();
            Assert.False(customStatus.Cancelled);
            Assert.True(customStatus.IsCustomDirectory);
            Assert.Equal(customCloudLikeDir, customStatus.EffectiveDirectory);
            Assert.Equal("okf-todo-daily-2026-12-21.db", customStatus.LastBackupFileName);
            Assert.True(File.Exists(Path.Combine(customCloudLikeDir, "okf-todo-daily-2026-12-21.db")));

            // 4. Restore dialog defaults its initial directory to the custom automatic backup folder when no manual backup folder exists.
            var maintenance = scope.ServiceProvider.GetRequiredService<DatabaseMaintenanceService>();
            var restoreAttempt = await maintenance.PrepareRestoreAsync();
            Assert.True(restoreAttempt.Cancelled);
            Assert.Equal(customCloudLikeDir, harness.RestorePicker.LastInitialDirectory);

            // 5. Resetting returns to <dbDir>\Backups.
            var resetStatus = await autoBackup.UpdateSettingsAsync(
                new AutomaticBackupSettingsSaveRequest(ResetToDefaultDirectory: true));
            Assert.False(resetStatus.IsCustomDirectory);
            Assert.Equal(Path.Combine(harness.RootDirectory, "Backups"), resetStatus.EffectiveDirectory);
        }
    }

    [Fact]
    public async Task CoordinatorAndFailureHandling_NeverThrowOnUnreachableFolderOrCloseTimeout_AndRecordErrorStatus()
    {
        using var harness = await AutomaticBackupTestHarness.CreateAsync(
            new DateTimeOffset(2026, 12, 21, 15, 0, 0, TimeSpan.FromHours(1)));

        await using (var scope = harness.Services.CreateAsyncScope())
        {
            var taskService = scope.ServiceProvider.GetRequiredService<TaskService>();
            await taskService.CreateAsync(
                new TaskSaveRequest(null, "Coordinator resilience check", "ERROR", null, "MARKDOWN", "URGENT", null, null, null, null),
                CancellationToken.None);
        }

        // 1. Coordinator background loop creates daily snapshot, then writes okf-todo-latest.db on dirty close.
        using (var coordinator = harness.Services.GetRequiredService<AutomaticBackupCoordinator>())
        {
            coordinator.Start(
                initialDelay: TimeSpan.Zero,
                checkInterval: TimeSpan.FromHours(1));

            var expectedDaily = Path.Combine(harness.RootDirectory, "Backups", "okf-todo-daily-2026-12-21.db");
            await using var statusScope = harness.Services.CreateAsyncScope();
            var preferences = statusScope.ServiceProvider.GetRequiredService<AppPreferenceService>();
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
            // The file is published before pruning and recording the completed backup.
            AutomaticBackupPreferenceDto recorded;
            while (true)
            {
                recorded = await preferences.GetAutomaticBackupPreferenceAsync(timeout.Token);
                Assert.Null(recorded.LastError);
                if (recorded.LastBackupFileName == Path.GetFileName(expectedDaily)) break;
                await Task.Delay(40, timeout.Token);
            }

            Assert.Equal(harness.TimeProvider.GetUtcNow(), recorded.LastBackupAtUtc);
            Assert.False(string.IsNullOrEmpty(recorded.LastBackupFingerprint));
            Assert.True(File.Exists(expectedDaily));

            await using (var editScope = harness.Services.CreateAsyncScope())
            {
                await editScope.ServiceProvider.GetRequiredService<TaskService>().CreateAsync(
                    new TaskSaveRequest(null, "Second task before window close", "NOTE", null, "MARKDOWN", "NORMAL", null, null, null, null),
                    CancellationToken.None);
            }

            coordinator.RunWindowClosingBackup(timeout: TimeSpan.FromSeconds(5));
            var closed = await preferences.GetAutomaticBackupPreferenceAsync(CancellationToken.None);
            Assert.Equal(AutomaticBackupService.LatestFileName, closed.LastBackupFileName);
            Assert.NotEqual(recorded.LastBackupFingerprint, closed.LastBackupFingerprint);
            Assert.Null(closed.LastError);
            Assert.True(File.Exists(Path.Combine(harness.RootDirectory, "Backups", AutomaticBackupService.LatestFileName)));
        }

        // 2. Simulate an unreachable / broken backup folder (a regular file blocking directory creation) and pre-cancelled close token.
        var blockingFileAsParent = Path.Combine(harness.RootDirectory, "broken-mount-file");
        await File.WriteAllTextAsync(blockingFileAsParent, "not a directory");
        var impossibleDirectory = Path.Combine(blockingFileAsParent, "Subfolder");
        await File.WriteAllTextAsync(
            harness.PreferencesPath,
            JsonSerializer.Serialize(new
            {
                autoBackupEnabled = true,
                autoBackupDirectory = impossibleDirectory,
                autoBackupRetentionCount = 14
            }));

        harness.TimeProvider.SetLocalTime(new DateTimeOffset(2026, 12, 22, 9, 0, 0, TimeSpan.FromHours(1)));
        await using (var failScope = harness.Services.CreateAsyncScope())
        {
            var autoBackup = failScope.ServiceProvider.GetRequiredService<AutomaticBackupService>();
            var failedDaily = await autoBackup.RunScheduledCheckAsync();
            Assert.Equal(AutomaticBackupRunOutcome.Failed, failedDaily.Outcome);
            Assert.NotNull(failedDaily.ErrorMessage);

            var statusAfterFailure = await autoBackup.GetStatusAsync();
            Assert.NotNull(statusAfterFailure.LastError);
            Assert.Contains("Could not", statusAfterFailure.LastError, StringComparison.Ordinal);

            using var cancelledCts = new CancellationTokenSource();
            await cancelledCts.CancelAsync();
            var timedOutClose = await autoBackup.RunCloseSnapshotIfDirtyAsync(cancelledCts.Token);
            Assert.Equal(AutomaticBackupRunOutcome.Failed, timedOutClose.Outcome);
            Assert.Contains("timed out", timedOutClose.ErrorMessage, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public async Task InMemoryDatabaseAndConcurrentManualAutomaticBackups_HandleSafelyWithoutCollision()
    {
        // 1. In-memory SQLite database skips automatic scheduled/close backups cleanly without throwing.
        await using (var inMemoryConnection = new SqliteConnection("Data Source=:memory:"))
        {
            await inMemoryConnection.OpenAsync();
            var tempPrefsPath = Path.Combine(Path.GetTempPath(), $"okf-auto-inmem-{Guid.NewGuid():N}.json");
            try
            {
                var services = new ServiceCollection();
                services.AddLogging();
                services.AddDbContext<AppDbContext>(options => options.UseSqlite(inMemoryConnection));
                services.AddSingleton(TimeProvider.System);
                services.AddSingleton<IAppPreferencePathProvider>(new FixedPreferencePathProvider(tempPrefsPath));
                services.AddSingleton<IBackupDestinationPicker, CancelledBackupPicker>();
                services.AddSingleton<IAutomaticBackupDirectoryPicker>(new ControllableDirectoryPicker());
                services.AddScoped<AppPreferenceService>();
                services.AddScoped<DatabaseBackupService>();
                services.AddScoped<AutomaticBackupService>();

                using var provider = services.BuildServiceProvider();
                await using var scope = provider.CreateAsyncScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                await db.Database.MigrateAsync();

                var autoBackup = scope.ServiceProvider.GetRequiredService<AutomaticBackupService>();
                var status = await autoBackup.GetStatusAsync();
                Assert.True(status.Enabled);
                Assert.Equal(AutomaticBackupRunOutcome.Skipped, (await autoBackup.RunScheduledCheckAsync()).Outcome);
                Assert.Equal(AutomaticBackupRunOutcome.Skipped, (await autoBackup.RunCloseSnapshotIfDirtyAsync()).Outcome);
            }
            finally
            {
                if (File.Exists(tempPrefsPath))
                {
                    File.Delete(tempPrefsPath);
                }
            }
        }

        // 2. Concurrent manual backup + automatic daily backup serialize via BackupOperationGate and produce two valid files.
        using var harness = await AutomaticBackupTestHarness.CreateAsync(
            new DateTimeOffset(2026, 12, 21, 16, 0, 0, TimeSpan.FromHours(1)));

        await using (var seedScope = harness.Services.CreateAsyncScope())
        {
            await seedScope.ServiceProvider.GetRequiredService<TaskService>().CreateAsync(
                new TaskSaveRequest(null, "Concurrent backup task", "REQUEST", null, "MARKDOWN", "NORMAL", null, null, null, null),
                CancellationToken.None);
        }

        var manualTarget = Path.Combine(harness.RootDirectory, "manual-concurrent.db");
        await using var scopeA = harness.Services.CreateAsyncScope();
        await using var scopeB = harness.Services.CreateAsyncScope();
        var manual = scopeA.ServiceProvider.GetRequiredService<DatabaseBackupService>();
        var automatic = scopeB.ServiceProvider.GetRequiredService<DatabaseBackupService>();
        var autoTarget = Path.Combine(harness.RootDirectory, "automatic-concurrent.db");
        var source = scopeA.ServiceProvider.GetRequiredService<AppDbContext>().Database.GetDbConnection();

        // Pause inside the manual backup, after it has acquired the gate and opened SQLite.
        var opened = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var release = new ManualResetEventSlim();
        source.StateChange += (_, change) =>
        {
            if (change.CurrentState != System.Data.ConnectionState.Open) return;
            opened.TrySetResult();
            if (!release.Wait(TimeSpan.FromSeconds(30))) throw new TimeoutException("Manual backup was never released.");
        };

        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var manualTask = Task.Run(() => manual.CreateSafetyBackupAsync(manualTarget, timeout.Token));
        Task<DatabaseBackupResult> autoTask;
        try
        {
            await Task.WhenAny(opened.Task, manualTask).WaitAsync(timeout.Token);
            Assert.True(opened.Task.IsCompletedSuccessfully);
            autoTask = automatic.CreateAutomaticSnapshotAsync(autoTarget, timeout.Token);
            Assert.False(manualTask.IsCompleted);
            Assert.False(autoTask.IsCompleted);
            Assert.False(File.Exists(autoTarget));
        }
        finally
        {
            release.Set();
            Assert.False((await manualTask).Cancelled);
        }

        Assert.False((await autoTask).Cancelled);
        foreach (var target in new[] { manualTarget, autoTarget })
        {
            await using var snapshot = new SqliteConnection($"Data Source={target};Mode=ReadOnly;Pooling=False");
            await snapshot.OpenAsync();
            await using var check = snapshot.CreateCommand();
            check.CommandText = "SELECT Title FROM TaskItems;";
            Assert.Equal("Concurrent backup task", await check.ExecuteScalarAsync());
        }

        var scheduled = await scopeB.ServiceProvider.GetRequiredService<AutomaticBackupService>()
            .RunScheduledCheckAsync(timeout.Token);
        Assert.Equal(AutomaticBackupRunOutcome.Created, scheduled.Outcome);
        Assert.True(File.Exists(scheduled.FilePath));
    }

    private sealed class AutomaticBackupTestHarness : IDisposable
    {
        private AutomaticBackupTestHarness(
            string rootDirectory,
            string databasePath,
            string preferencesPath,
            MutableTimeProvider timeProvider,
            ControllableDirectoryPicker directoryPicker,
            CapturingCancelledRestorePicker restorePicker,
            ServiceProvider services)
        {
            RootDirectory = rootDirectory;
            DatabasePath = databasePath;
            PreferencesPath = preferencesPath;
            TimeProvider = timeProvider;
            DirectoryPicker = directoryPicker;
            RestorePicker = restorePicker;
            Services = services;
        }

        public string RootDirectory { get; }
        public string DatabasePath { get; }
        public string PreferencesPath { get; }
        public MutableTimeProvider TimeProvider { get; }
        public ControllableDirectoryPicker DirectoryPicker { get; }
        public CapturingCancelledRestorePicker RestorePicker { get; }
        public ServiceProvider Services { get; }

        public static async Task<AutomaticBackupTestHarness> CreateAsync(DateTimeOffset initialLocalTime)
        {
            var rootDirectory = Path.Combine(
                Path.GetTempPath(),
                "Okf-Todo.AutoBackupTests",
                Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(rootDirectory);

            var databasePath = Path.Combine(rootDirectory, "okf-todo.db");
            var preferencesPath = Path.Combine(rootDirectory, "app-preferences.json");
            var timeProvider = new MutableTimeProvider(initialLocalTime);
            var directoryPicker = new ControllableDirectoryPicker();
            var restorePicker = new CapturingCancelledRestorePicker();

            var services = new ServiceCollection();
            services.AddLogging();
            services.AddDbContext<AppDbContext>(options =>
                options.UseSqlite(DatabasePathProvider.CreateConnectionString(databasePath, pooling: false)));
            services.AddSingleton<TimeProvider>(timeProvider);
            services.AddSingleton<HtmlSanitizerService>();
            services.AddSingleton<IAppPreferencePathProvider>(new FixedPreferencePathProvider(preferencesPath));
            services.AddSingleton<IBackupDestinationPicker, CancelledBackupPicker>();
            services.AddSingleton<IDatabaseRestoreSourcePicker>(restorePicker);
            services.AddSingleton<IAutomaticBackupDirectoryPicker>(directoryPicker);
            services.AddScoped<LookupSeedService>();
            services.AddScoped<TaskLifecycleService>();
            services.AddScoped<TaskListService>();
            services.AddScoped<TaskService>();
            services.AddScoped<TaskChecklistService>();
            services.AddScoped<TaskRelationService>();
            services.AddScoped<TaskAttachmentService>();
            services.AddScoped<ImageService>();
            services.AddScoped<AppPreferenceService>();
            services.AddScoped<DatabaseBackupService>();
            services.AddScoped<AutomaticBackupService>();
            services.AddSingleton<AutomaticBackupCoordinator>();
            services.AddScoped<DatabaseMaintenanceService>();
            services.AddSingleton<ApplicationCommandService>();
            services.AddSingleton<BridgeMessageHandler>();

            var provider = services.BuildServiceProvider();
            await using (var scope = provider.CreateAsyncScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                await db.Database.MigrateAsync();
                await scope.ServiceProvider.GetRequiredService<LookupSeedService>().SeedAsync();
                await scope.ServiceProvider.GetRequiredService<TaskListService>().EnsureDefaultListAsync();
            }

            return new AutomaticBackupTestHarness(
                rootDirectory,
                databasePath,
                preferencesPath,
                timeProvider,
                directoryPicker,
                restorePicker,
                provider);
        }

        public void Dispose()
        {
            Services.Dispose();
            SqliteConnection.ClearAllPools();
            OkfTodo.TestSupport.TestDirectory.Delete(RootDirectory);
        }
    }

    private sealed class MutableTimeProvider : TimeProvider
    {
        private DateTimeOffset currentUtc;
        private TimeZoneInfo localZone;

        public MutableTimeProvider(DateTimeOffset initialLocalTime)
        {
            localZone = TimeZoneInfo.CreateCustomTimeZone(
                "TestLocal",
                initialLocalTime.Offset,
                "TestLocal",
                "TestLocal");
            currentUtc = initialLocalTime.ToUniversalTime();
        }

        public override TimeZoneInfo LocalTimeZone => localZone;

        public override DateTimeOffset GetUtcNow() => currentUtc;

        public void Advance(TimeSpan delta) => currentUtc = currentUtc.Add(delta);

        public void SetLocalTime(DateTimeOffset localTime)
        {
            localZone = TimeZoneInfo.CreateCustomTimeZone(
                "TestLocal",
                localTime.Offset,
                "TestLocal",
                "TestLocal");
            currentUtc = localTime.ToUniversalTime();
        }
    }

    private sealed class FixedPreferencePathProvider(string path) : IAppPreferencePathProvider
    {
        public string GetPreferencesPath() => path;
    }

    private sealed class CancelledBackupPicker : IBackupDestinationPicker
    {
        public Task<string?> PickAsync(
            string suggestedFileName,
            string? initialDirectory,
            CancellationToken cancellationToken) => Task.FromResult<string?>(null);
    }

    private sealed class ControllableDirectoryPicker : IAutomaticBackupDirectoryPicker
    {
        public string? NextDirectory { get; set; }

        public Task<string?> PickDirectoryAsync(
            string? initialDirectory,
            CancellationToken cancellationToken) => Task.FromResult(NextDirectory);
    }

    private sealed class CapturingCancelledRestorePicker : IDatabaseRestoreSourcePicker
    {
        public string? LastInitialDirectory { get; private set; }

        public Task<string?> PickAsync(
            string? initialDirectory,
            CancellationToken cancellationToken)
        {
            LastInitialDirectory = initialDirectory;
            return Task.FromResult<string?>(null);
        }
    }
}
