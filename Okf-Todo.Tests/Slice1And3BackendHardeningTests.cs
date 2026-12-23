using System.ComponentModel;
using System.Diagnostics;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Photino.Okf_Todo.Bridge;
using Photino.Okf_Todo.Data;
using Photino.Okf_Todo.Services;

namespace Okf_Todo.Tests;

public sealed class Slice1And3BackendHardeningTests
{
    [Fact]
    public async Task OverdueBoundary_UsesLocalDateFromTimeProviderAcrossPositiveAndNegativeUtcOffsets()
    {
        var directory = CreateTempDirectory();
        var databasePath = Path.Combine(directory, "overdue-timezone.db");

        try
        {
            using var loggerFactory = LoggerFactory.Create(_ => { });

            // Scenario 1: Denmark / UTC+2 at 2026-12-20 00:30 local (UTC is still 2026-12-19 22:30Z).
            // Local "today" is 2026-12-20, so a task due 2026-12-19 MUST already be overdue.
            var utcPlusTwo = TimeZoneInfo.CreateCustomTimeZone(
                "Test-UTC+2",
                TimeSpan.FromHours(2),
                "Test UTC+2",
                "Test UTC+2");
            var denmarkMidnightClock = new FixedTimeProvider(
                new DateTimeOffset(2026, 12, 19, 22, 30, 0, TimeSpan.Zero),
                utcPlusTwo);

            int dueDec19Id;
            int dueDec20Id;
            await using (var context = CreateFileContext(databasePath))
            {
                await InitializeSchemaAsync(context, loggerFactory);
                var service = CreateTaskService(context, loggerFactory, denmarkMidnightClock);

                var dueDec19 = await service.CreateAsync(
                    new TaskSaveRequest(
                        null,
                        "Due 19 Dec",
                        "REQUEST",
                        null,
                        "MARKDOWN",
                        "NORMAL",
                        null,
                        null,
                        null,
                        new DateTime(2026, 12, 19, 16, 45, 0, DateTimeKind.Unspecified)),
                    CancellationToken.None);
                dueDec19Id = dueDec19.Id;

                // Non-midnight deadline input is normalized to date-only midnight.
                Assert.Equal(new DateTime(2026, 12, 19, 0, 0, 0, DateTimeKind.Unspecified), dueDec19.Deadline);

                var dueDec20 = await service.CreateAsync(
                    new TaskSaveRequest(
                        null,
                        "Due 20 Dec",
                        "REQUEST",
                        null,
                        "MARKDOWN",
                        "NORMAL",
                        null,
                        null,
                        null,
                        new DateTime(2026, 12, 20, 0, 0, 0, DateTimeKind.Unspecified)),
                    CancellationToken.None);
                dueDec20Id = dueDec20.Id;

                var overdueInDenmark = await service.ListAsync(
                    new TaskListRequest("overdue"),
                    CancellationToken.None);
                Assert.Equal([dueDec19Id], overdueInDenmark.Select(item => item.Id));

                var attentionInDenmark = await service.ListAsync(
                    new TaskListRequest("attention"),
                    CancellationToken.None);
                Assert.Equal([dueDec19Id], attentionInDenmark.Select(item => item.Id));

                var actNowInDenmark = await service.ListAsync(
                    new TaskListRequest("actnow"),
                    CancellationToken.None);
                Assert.Equal([dueDec19Id], actNowInDenmark.Select(item => item.Id));

                var activeTriageInDenmark = await service.ListAsync(
                    new TaskListRequest("active"),
                    CancellationToken.None);
                Assert.Equal([dueDec19Id, dueDec20Id], activeTriageInDenmark.Select(item => item.Id));
            }

            // Scenario 2: Americas / UTC-5 at 2026-12-19 20:00 local (UTC is already 2026-12-20 01:00Z).
            // Local "today" is still 2026-12-19, so a task due 2026-12-19 MUST NOT be overdue yet.
            var utcMinusFive = TimeZoneInfo.CreateCustomTimeZone(
                "Test-UTC-5",
                TimeSpan.FromHours(-5),
                "Test UTC-5",
                "Test UTC-5");
            var americasEveningClock = new FixedTimeProvider(
                new DateTimeOffset(2026, 12, 20, 1, 0, 0, TimeSpan.Zero),
                utcMinusFive);

            await using (var context = CreateFileContext(databasePath))
            {
                var service = CreateTaskService(context, loggerFactory, americasEveningClock);

                var overdueInAmericas = await service.ListAsync(
                    new TaskListRequest("overdue"),
                    CancellationToken.None);
                Assert.Empty(overdueInAmericas);

                var attentionInAmericas = await service.ListAsync(
                    new TaskListRequest("attention"),
                    CancellationToken.None);
                Assert.Empty(attentionInAmericas);
            }
        }
        finally
        {
            DeleteTempDirectory(directory);
        }
    }

    [Fact]
    public async Task TaskListSearch_IsCaseInsensitiveAcrossUnicodeFieldsAndTreatsWildcardsLiterally()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        using var loggerFactory = LoggerFactory.Create(_ => { });

        // Explicitly pass a pre-opened SqliteConnection without DatabasePathProvider to verify
        // AppDbContext.OnConfiguring registers okf_contains_ci on already-open connections too.
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(connection)
            .Options;

        await using var context = new AppDbContext(options);
        await InitializeSchemaAsync(context, loggerFactory);
        var service = CreateTaskService(context, loggerFactory);

        var titleMatch = await service.CreateAsync(
            new TaskSaveRequest(
                null,
                "Æblegrød til Mødet i Ålborg",
                "REQUEST",
                "Plain body",
                "MARKDOWN",
                "NORMAL",
                null,
                "REF-100",
                null,
                null),
            CancellationToken.None);

        var metadataMatch = await service.CreateAsync(
            new TaskSaveRequest(
                null,
                "Routine review",
                "REQUEST",
                "Indeholder Øvrige Noter med 100% dækning og foo_bar nøgle",
                "MARKDOWN",
                "NORMAL",
                "EMAIL",
                "Kilde-ÆØÅ-42",
                null,
                null,
                ActiveWaitingForLabel: null,
                Tags: ["Årsplan-Tag"],
                Owner: "Søren Dalby",
                Responsible: "Bjørn Kærsgaard"),
            CancellationToken.None);

        _ = await service.CreateAsync(
            new TaskSaveRequest(
                null,
                "Unrelated task with 1000 items and fooxbar text",
                "REQUEST",
                "Nothing matching",
                "MARKDOWN",
                "NORMAL",
                null,
                null,
                null,
                null),
            CancellationToken.None);

        async Task<int[]> SearchIdsAsync(string term)
        {
            var items = await service.ListAsync(
                new TaskListRequest("active", Search: term),
                CancellationToken.None);
            return items.Select(item => item.Id).ToArray();
        }

        Assert.Equal([titleMatch.Id], await SearchIdsAsync("æblegrød til mødet i ålborg"));
        Assert.Equal([metadataMatch.Id], await SearchIdsAsync("øvrige noter"));
        Assert.Equal([metadataMatch.Id], await SearchIdsAsync("kilde-æøå-42"));
        Assert.Equal([metadataMatch.Id], await SearchIdsAsync("SØREN DALBY"));
        Assert.Equal([metadataMatch.Id], await SearchIdsAsync("bjørn kærsgaard"));
        Assert.Equal([metadataMatch.Id], await SearchIdsAsync("årsplan-tag"));

        // SQL LIKE wildcards '%' and '_' must match literally, not match "1000" or "fooxbar".
        Assert.Equal([metadataMatch.Id], await SearchIdsAsync("100%"));
        Assert.Equal([metadataMatch.Id], await SearchIdsAsync("FOO_BAR"));
    }

    private static async Task WithWriteLockAsync(SqliteConnection writer, Func<Task> contend)
    {
        // Acquire on the calling path so a failed BEGIN reaches the test immediately.
        await using var begin = writer.CreateCommand();
        begin.CommandText = "BEGIN IMMEDIATE;";
        await begin.ExecuteNonQueryAsync();
        // Do not start the release timer until the contender has actually hit SQLITE_BUSY.
        var busy = await Assert.ThrowsAsync<SqliteException>(contend);
        Assert.Equal(5, busy.SqliteErrorCode);
        var release = ReleaseAfterContentionAsync();
        try
        {
            await contend();
        }
        finally
        {
            await release;
        }

        async Task ReleaseAfterContentionAsync()
        {
            // SQLite may block the contender synchronously. Release on the thread pool.
            await Task.Delay(350).ConfigureAwait(false);
            await using var commit = writer.CreateCommand();
            commit.CommandText = "COMMIT;";
            await commit.ExecuteNonQueryAsync().ConfigureAwait(false);
        }
    }

    [Fact]
    public async Task SqliteWriter_FailedBeginReachesCallerWithoutStartingContender()
    {
        await using var writer = new SqliteConnection("Data Source=:memory:");
        await writer.OpenAsync();
        await using var begin = writer.CreateCommand();
        begin.CommandText = "BEGIN IMMEDIATE;";
        await begin.ExecuteNonQueryAsync();
        await Assert.ThrowsAsync<SqliteException>(() =>
            WithWriteLockAsync(writer, () => throw new InvalidOperationException("Unexpected contender"))
                .WaitAsync(TimeSpan.FromSeconds(5)));
    }

    [Fact]
    public async Task SqliteWalAndBusyTimeout_AllowConcurrentWritesAndExportPortableReadOnlyBackups()
    {
        var directory = CreateTempDirectory();
        var databasePath = Path.Combine(directory, "wal-concurrency.db");
        var backupPath = Path.Combine(directory, "readonly-copy", "portable-backup.db");
        var restoreTargetPath = Path.Combine(directory, "restore-target", "okf-todo.db");
        Directory.CreateDirectory(Path.GetDirectoryName(restoreTargetPath)!);

        try
        {
            using var loggerFactory = LoggerFactory.Create(_ => { });

            await using (var context = CreateFileContext(databasePath, pooling: true))
            {
                await InitializeSchemaAsync(context, loggerFactory);

                var dbConnection = (SqliteConnection)context.Database.GetDbConnection();
                if (dbConnection.State != System.Data.ConnectionState.Open)
                {
                    await context.Database.OpenConnectionAsync();
                }

                await using (var journalCmd = dbConnection.CreateCommand())
                {
                    journalCmd.CommandText = "PRAGMA journal_mode;";
                    var journalMode = Convert.ToString(await journalCmd.ExecuteScalarAsync());
                    Assert.Equal("wal", journalMode, ignoreCase: true);
                }

                await using (var busyCmd = dbConnection.CreateCommand())
                {
                    busyCmd.CommandText = "PRAGMA busy_timeout;";
                    var busyTimeout = Convert.ToInt32(await busyCmd.ExecuteScalarAsync());
                    Assert.Equal(SqliteConnectionSetupInterceptor.BusyTimeoutMilliseconds, busyTimeout);
                }

                // Deterministic regression check for connection pool eviction / ClearAllPools():
                // closing the DbConnection, clearing all pools, and reopening (both directly and via EF Core)
                // must re-apply busy_timeout and okf_contains_ci on the new underlying sqlite3 handle.
                await context.Database.CloseConnectionAsync();
                SqliteConnection.ClearAllPools();
                await dbConnection.OpenAsync();
                await using (var busyAfterDirectReopenCmd = dbConnection.CreateCommand())
                {
                    busyAfterDirectReopenCmd.CommandText = "PRAGMA busy_timeout;";
                    var busyAfterDirectReopen = Convert.ToInt32(await busyAfterDirectReopenCmd.ExecuteScalarAsync());
                    Assert.Equal(SqliteConnectionSetupInterceptor.BusyTimeoutMilliseconds, busyAfterDirectReopen);
                }
                await using (var udfAfterDirectReopenCmd = dbConnection.CreateCommand())
                {
                    udfAfterDirectReopenCmd.CommandText = "SELECT okf_contains_ci('Søren', 'SØREN');";
                    Assert.Equal(1L, Convert.ToInt64(await udfAfterDirectReopenCmd.ExecuteScalarAsync()));
                }

                // The first save must hit a real lock. Retry on the same connection while the
                // writer releases the lock within the configured busy timeout.
                await using var rawWriter = new SqliteConnection(
                    DatabasePathProvider.CreateConnectionString(databasePath, pooling: false));
                await rawWriter.OpenAsync();
                await using var contenderContext = CreateFileContext(databasePath, pooling: true);
                await contenderContext.Database.OpenConnectionAsync();
                var contenderService = CreateTaskService(contenderContext, loggerFactory);
                await WithWriteLockAsync(rawWriter, async () =>
                {
                    var createdUnderContention = await contenderService.CreateAsync(
                        new TaskSaveRequest(
                            null,
                            "Saved cleanly after busy_timeout wait",
                            "REQUEST",
                            null,
                            "MARKDOWN",
                            "NORMAL",
                            null,
                            null,
                            null,
                            null),
                        CancellationToken.None);
                    Assert.True(createdUnderContention.Id > 0);
                });

                // Export a backup from the active WAL database and verify the exported .db file is
                // converted to single-file DELETE journal mode so ReadOnly inspection and restore work
                // with zero -shm/-wal sidecars.
                var preferenceService = new AppPreferenceService(
                    context,
                    new FixedPreferencePathProvider(Path.Combine(directory, "prefs.json")),
                    loggerFactory.CreateLogger<AppPreferenceService>());
                var backupService = new DatabaseBackupService(
                    context,
                    new FixedBackupPicker(backupPath),
                    preferenceService,
                    loggerFactory.CreateLogger<DatabaseBackupService>());

                var backupResult = await backupService.CreateAsync(CancellationToken.None);
                Assert.False(backupResult.Cancelled);
                Assert.True(File.Exists(backupPath));
                Assert.False(File.Exists($"{backupPath}-wal"));
                Assert.False(File.Exists($"{backupPath}-shm"));
            }

            await using (var readOnlyInspection = new SqliteConnection(new SqliteConnectionStringBuilder
            {
                DataSource = backupPath,
                Mode = SqliteOpenMode.ReadOnly,
                Pooling = false
            }.ToString()))
            {
                await readOnlyInspection.OpenAsync();
                await using var countCmd = readOnlyInspection.CreateCommand();
                countCmd.CommandText = "SELECT COUNT(*) FROM TaskItems;";
                Assert.Equal(1L, Convert.ToInt64(await countCmd.ExecuteScalarAsync()));
            }

            // Prepare and apply a restore from that WAL-exported backup onto another managed database.
            await using (var targetContext = CreateFileContext(restoreTargetPath, pooling: false))
            {
                await InitializeSchemaAsync(targetContext, loggerFactory);
                var preferenceService = new AppPreferenceService(
                    targetContext,
                    new FixedPreferencePathProvider(Path.Combine(directory, "restore-prefs.json")),
                    loggerFactory.CreateLogger<AppPreferenceService>());
                var backupService = new DatabaseBackupService(
                    targetContext,
                    new FixedBackupPicker(null),
                    preferenceService,
                    loggerFactory.CreateLogger<DatabaseBackupService>());
                var maintenanceService = new DatabaseMaintenanceService(
                    targetContext,
                    new FixedRestorePicker(backupPath),
                    preferenceService,
                    backupService,
                    loggerFactory,
                    loggerFactory.CreateLogger<DatabaseMaintenanceService>());

                var restoreResult = await maintenanceService.PrepareRestoreAsync();
                Assert.False(restoreResult.Cancelled);
            }

            PendingDatabaseOperationApplier.Apply(
                restoreTargetPath,
                loggerFactory.CreateLogger("WalRestoreVerification"));

            await using (var verifiedRestoreContext = CreateFileContext(restoreTargetPath, pooling: false))
            {
                var restoredTitle = await verifiedRestoreContext.TaskItems
                    .Select(item => item.Title)
                    .SingleAsync();
                Assert.Equal("Saved cleanly after busy_timeout wait", restoredTitle);
            }
        }
        finally
        {
            DeleteTempDirectory(directory);
        }
    }

    [Fact]
    public void SystemExternalLinkLauncher_AllowsNullProcessHandleWhenReusingOpenBrowserAndPropagatesErrors()
    {
        using var loggerFactory = LoggerFactory.Create(_ => { });
        ProcessStartInfo? capturedStartInfo = null;

        var reuseBrowserLauncher = new SystemExternalLinkLauncher(startInfo =>
        {
            capturedStartInfo = startInfo;
            return null;
        });
        var service = new ExternalLinkService(
            reuseBrowserLauncher,
            loggerFactory.CreateLogger<ExternalLinkService>());

        var opened = service.Open(new ExternalLinkOpenRequest("https://dalby.md"));
        Assert.Equal("https://dalby.md", opened.Url);
        Assert.NotNull(capturedStartInfo);
        Assert.True(capturedStartInfo!.UseShellExecute);
        Assert.Equal("https://dalby.md/", capturedStartInfo.FileName);

        var unsupported = Assert.Throws<BridgeException>(() =>
            service.Open(new ExternalLinkOpenRequest("https://evil.example")));
        Assert.Equal("UnsupportedExternalLink", unsupported.Code);

        var failingLauncher = new SystemExternalLinkLauncher(_ =>
            throw new Win32Exception("Simulated OS browser launch failure."));
        var failingService = new ExternalLinkService(
            failingLauncher,
            loggerFactory.CreateLogger<ExternalLinkService>());

        var failed = Assert.Throws<BridgeException>(() =>
            failingService.Open(new ExternalLinkOpenRequest("https://github.com/dalby-md/Okf-Todo")));
        Assert.Equal("ExternalLinkOpenFailed", failed.Code);
    }

    [Fact]
    public async Task TaskService_CreateAndUpdateRollBackAllPartialChangesWhenTrailingStepFails()
    {
        var directory = CreateTempDirectory();
        var databasePath = Path.Combine(directory, "transactional-writes.db");

        try
        {
            using var loggerFactory = LoggerFactory.Create(_ => { });
            int completedTaskId;

            await using (var setupContext = CreateFileContext(databasePath, pooling: false))
            {
                await InitializeSchemaAsync(setupContext, loggerFactory);
                var setupService = CreateTaskService(setupContext, loggerFactory);

                var task = await setupService.CreateAsync(
                    new TaskSaveRequest(
                        null,
                        "Original title",
                        "REQUEST",
                        "<p>Original body</p>",
                        "HTML",
                        "NORMAL",
                        null,
                        null,
                        null,
                        new DateTime(2026, 12, 25)),
                    CancellationToken.None);
                completedTaskId = task.Id;
                await setupService.CompleteAsync(completedTaskId, CancellationToken.None);
            }

            int logCountBeforeFailedUpdate;
            await using (var countContext = CreateFileContext(databasePath, pooling: false))
            {
                logCountBeforeFailedUpdate = await countContext.TaskLogEntries
                    .CountAsync(entry => entry.TaskId == completedTaskId);
            }

            // UpdateAsync modifies Title, Body, Type, Priority, and Deadline BEFORE calling ApplyWaitingForAsync.
            // Because the task is COMPLETED, ApplyWaitingForAsync throws ValidationException.
            // Every earlier field mutation and log entry MUST roll back atomically.
            await using (var failingContext = CreateFileContext(databasePath, pooling: false))
            {
                var failingService = CreateTaskService(failingContext, loggerFactory);
                var ex = await Assert.ThrowsAsync<ValidationException>(() =>
                    failingService.UpdateAsync(
                        new TaskSaveRequest(
                            completedTaskId,
                            "Partially mutated title that must roll back",
                            "ERROR",
                            "<p>Mutated body</p>",
                            "HTML",
                            "URGENT",
                            "EMAIL",
                            "INC-999",
                            null,
                            new DateTime(2027, 1, 10),
                            ActiveWaitingForLabel: "Invalid waiting on completed task",
                            Tags: ["should-not-commit"]),
                        CancellationToken.None));
                Assert.Equal("taskStatus", ex.Field);
            }

            await using (var verifyContext = CreateFileContext(databasePath, pooling: false))
            {
                var verifyService = CreateTaskService(verifyContext, loggerFactory);
                var unchanged = await verifyService.GetAsync(completedTaskId, CancellationToken.None);

                Assert.Equal("Original title", unchanged.Title);
                Assert.Equal("<p>Original body</p>", unchanged.Body);
                Assert.Equal("REQUEST", unchanged.TaskTypeCode);
                Assert.Equal("NORMAL", unchanged.TaskPriorityCode);
                Assert.Null(unchanged.TaskSourceCode);
                Assert.Null(unchanged.SourceReference);
                Assert.Equal(new DateTime(2026, 12, 25), unchanged.Deadline);
                Assert.Empty(unchanged.Tags);
                Assert.Equal(
                    logCountBeforeFailedUpdate,
                    await verifyContext.TaskLogEntries.CountAsync(entry => entry.TaskId == completedTaskId));

                // Also verify synchronous AppDbContext.SaveChanges() normalizes IsSelected atomically.
                var types = await verifyContext.TaskTypes.OrderBy(t => t.Id).ToListAsync();
                types[0].IsSelected = true;
                verifyContext.SaveChanges();
                types[1].IsSelected = true;
                verifyContext.SaveChanges();

                var selectedIds = await verifyContext.TaskTypes
                    .AsNoTracking()
                    .Where(t => t.IsSelected)
                    .Select(t => t.Id)
                    .ToListAsync();
                Assert.Equal([types[1].Id], selectedIds);
            }
        }
        finally
        {
            DeleteTempDirectory(directory);
        }
    }

    [Fact]
    public async Task Base64LimitsAttachmentFilenamesAndNullDtoProperties_ReturnCleanValidationErrors()
    {
        var directory = CreateTempDirectory();
        var databasePath = Path.Combine(directory, "validation-guards.db");

        try
        {
            using var services = BuildBridgeServices(databasePath, Path.Combine(directory, "prefs.json"));
            await using (var initScope = services.CreateAsyncScope())
            {
                var db = initScope.ServiceProvider.GetRequiredService<AppDbContext>();
                var lf = initScope.ServiceProvider.GetRequiredService<ILoggerFactory>();
                await InitializeSchemaAsync(db, lf);
            }

            // 1. Pre-decode Base64 size checks reject oversized inputs before allocating decoded buffers.
            Assert.True(TaskAttachmentService.ExceedsPreDecodeBase64Limit(new string('A', 35_000_000)));
            Assert.False(TaskAttachmentService.ExceedsPreDecodeBase64Limit("SGVsbG8="));
            Assert.True(ImageService.ExceedsPreDecodeBase64Limit(new string('A', 7_100_000)));
            Assert.False(ImageService.ExceedsPreDecodeBase64Limit("SGVsbG8="));

            int taskId;
            await using (var scope = services.CreateAsyncScope())
            {
                var taskService = scope.ServiceProvider.GetRequiredService<TaskService>();
                var attachmentService = scope.ServiceProvider.GetRequiredService<TaskAttachmentService>();
                var imageService = scope.ServiceProvider.GetRequiredService<ImageService>();

                var created = await taskService.CreateAsync(
                    new TaskSaveRequest(null, "Attachment host", "REQUEST", null, "MARKDOWN", "NORMAL", null, null, null, null),
                    CancellationToken.None);
                taskId = created.Id;

                // Path traversal filename strips directory segments safely; "." and ".." are rejected.
                var savedAttachments = await attachmentService.CreateAsync(
                    new TaskAttachmentCreateRequest(
                        taskId,
                        "../../unsafe/path/report.txt",
                        "text/plain",
                        Convert.ToBase64String("hello"u8),
                        null),
                    CancellationToken.None);
                Assert.Equal("report.txt", Assert.Single(savedAttachments).FileName);

                await Assert.ThrowsAsync<ValidationException>(() =>
                    attachmentService.CreateAsync(
                        new TaskAttachmentCreateRequest(taskId, "..", "text/plain", "SGVsbG8=", null),
                        CancellationToken.None));
                await Assert.ThrowsAsync<ValidationException>(() =>
                    attachmentService.CreateAsync(
                        new TaskAttachmentCreateRequest(taskId, "bad.bin", "application/octet-stream", "not-valid-base64!!!", null),
                        CancellationToken.None));
                var tooBigAttachment = await Assert.ThrowsAsync<ValidationException>(() =>
                    attachmentService.CreateAsync(
                        new TaskAttachmentCreateRequest(taskId, "huge.bin", "application/octet-stream", new string('A', 35_000_000), null),
                        CancellationToken.None));
                Assert.Contains("25 MB", tooBigAttachment.Message, StringComparison.Ordinal);

                var tooBigImage = await Assert.ThrowsAsync<BridgeException>(() =>
                    imageService.CreateAsync(
                        new ImageCreateRequest(null, taskId, "huge.png", "image/png", new string('A', 7_100_000), null, null),
                        CancellationToken.None));
                Assert.Equal("ImageTooLarge", tooBigImage.Code);
            }

            // 2. Explicit JSON null properties on bridge request DTOs must return clean validation errors,
            // never UnexpectedError / NullReferenceException / ArgumentNullException.
            var bridge = services.GetRequiredService<BridgeMessageHandler>();
            (string Type, string RawPayloadJson)[] malformedPayloads =
            [
                ("task.checklist.reorder", $$"""{"taskId":{{taskId}},"orderedChecklistItemIds":null}"""),
                ("task.checklist.create", $$"""{"taskId":{{taskId}},"text":null}"""),
                ("taskList.reorder", """{"orderedIds":null}"""),
                ("taskList.undoMove", """{"items":null}"""),
                ("task.relation.create", $$"""{"taskId":{{taskId}},"targetTaskId":{{taskId}},"relationTypeCode":null}"""),
                ("lookup.settings.create", """{"group":null,"code":null,"name":null,"sortOrder":10,"isActive":true,"isSelected":false}"""),
                ("lookup.settings.update", """{"group":"taskTypes","code":null,"name":null,"sortOrder":10,"isActive":true,"isSelected":false}"""),
                ("lookup.settings.delete", """{"group":null,"code":null}"""),
                ("lookup.settings.reorder", """{"group":"taskTypes","orderedCodes":null}"""),
                ("tag.settings.rename", """{"tagId":1,"value":null}"""),
                ("task.comment.create", $$"""{"taskId":{{taskId}},"commentText":null}"""),
                ("task.attachment.create", $$"""{"taskId":{{taskId}},"fileName":"a.txt","base64Data":null}"""),
                ("image.create", $$"""{"taskId":{{taskId}},"mimeType":null,"base64Data":null}""")
            ];

            for (var index = 0; index < malformedPayloads.Length; index++)
            {
                var (commandType, payloadJson) = malformedPayloads[index];
                var envelope = $$"""{"messageId":"null-check-{{index}}","type":"{{commandType}}","payload":{{payloadJson}}}""";
                var responseJson = await bridge.HandleAsync(envelope);
                using var doc = JsonDocument.Parse(responseJson);
                Assert.False(doc.RootElement.GetProperty("ok").GetBoolean(), responseJson);
                var errorCode = doc.RootElement.GetProperty("error").GetProperty("code").GetString();
                Assert.NotEqual("UnexpectedError", errorCode);
                Assert.Contains(errorCode, new[] { "ValidationFailed", "UnsupportedImageType" });
            }
        }
        finally
        {
            DeleteTempDirectory(directory);
        }
    }

    [Fact]
    public async Task DatabaseMaintenanceService_RejectsInvalidRestoreSourcesAndLockedPendingApply()
    {
        var directory = CreateTempDirectory();
        var activePath = Path.Combine(directory, "okf-todo.db");

        try
        {
            using var loggerFactory = LoggerFactory.Create(_ => { });
            await using (var setupContext = CreateFileContext(activePath, pooling: false))
            {
                await InitializeSchemaAsync(setupContext, loggerFactory);
            }

            async Task<DatabaseMaintenanceService> CreateMaintenanceAsync(AppDbContext db, string? sourcePath)
            {
                var prefs = new AppPreferenceService(
                    db,
                    new FixedPreferencePathProvider(Path.Combine(directory, "prefs.json")),
                    loggerFactory.CreateLogger<AppPreferenceService>());
                var backup = new DatabaseBackupService(
                    db,
                    new FixedBackupPicker(null),
                    prefs,
                    loggerFactory.CreateLogger<DatabaseBackupService>());
                await Task.CompletedTask;
                return new DatabaseMaintenanceService(
                    db,
                    new FixedRestorePicker(sourcePath),
                    prefs,
                    backup,
                    loggerFactory,
                    loggerFactory.CreateLogger<DatabaseMaintenanceService>());
            }

            // 1. Self-restore rejected
            await using (var db = CreateFileContext(activePath, pooling: false))
            {
                var svc = await CreateMaintenanceAsync(db, activePath);
                var ex = await Assert.ThrowsAsync<ValidationException>(() => svc.PrepareRestoreAsync());
                Assert.Equal("sourcePath", ex.Field);
            }

            // 2. Missing file rejected
            await using (var db = CreateFileContext(activePath, pooling: false))
            {
                var svc = await CreateMaintenanceAsync(db, Path.Combine(directory, "does-not-exist.db"));
                var ex = await Assert.ThrowsAsync<ValidationException>(() => svc.PrepareRestoreAsync());
                Assert.Equal("sourcePath", ex.Field);
            }

            // 3. Corrupt non-SQLite file rejected with clean ValidationException
            var corruptPath = Path.Combine(directory, "corrupt.db");
            await File.WriteAllBytesAsync(corruptPath, "not a sqlite file at all"u8.ToArray());
            await using (var db = CreateFileContext(activePath, pooling: false))
            {
                var svc = await CreateMaintenanceAsync(db, corruptPath);
                var corruptEx = await Assert.ThrowsAsync<ValidationException>(() => svc.PrepareRestoreAsync());
                Assert.Equal("sourcePath", corruptEx.Field);
            }

            // 4. Pre-migration database (has TaskItems table, no __EFMigrationsHistory) rejected
            var preMigrationPath = Path.Combine(directory, "pre-migration.db");
            await using (var raw = new SqliteConnection(
                DatabasePathProvider.CreateConnectionString(preMigrationPath, pooling: false)))
            {
                await raw.OpenAsync();
                await using var cmd = raw.CreateCommand();
                cmd.CommandText = "CREATE TABLE TaskItems (Id INTEGER PRIMARY KEY, Title TEXT NOT NULL);";
                await cmd.ExecuteNonQueryAsync();
            }

            await using (var db = CreateFileContext(activePath, pooling: false))
            {
                var svc = await CreateMaintenanceAsync(db, preMigrationPath);
                var ex = await Assert.ThrowsAsync<ValidationException>(() => svc.PrepareRestoreAsync());
                Assert.Contains("predates", ex.Message, StringComparison.OrdinalIgnoreCase);
            }

            // 5. Future-migration database rejected
            var futureMigrationPath = Path.Combine(directory, "future-migration.db");
            File.Copy(activePath, futureMigrationPath);
            await using (var raw = new SqliteConnection(
                DatabasePathProvider.CreateConnectionString(futureMigrationPath, pooling: false)))
            {
                await raw.OpenAsync();
                await using var cmd = raw.CreateCommand();
                cmd.CommandText = "INSERT INTO __EFMigrationsHistory (MigrationId, ProductVersion) VALUES ('20991231000000_FutureSchema', '99.0.0');";
                await cmd.ExecuteNonQueryAsync();
            }

            await using (var db = CreateFileContext(activePath, pooling: false))
            {
                var svc = await CreateMaintenanceAsync(db, futureMigrationPath);
                var ex = await Assert.ThrowsAsync<ValidationException>(() => svc.PrepareRestoreAsync());
                Assert.Contains("newer or incompatible", ex.Message, StringComparison.OrdinalIgnoreCase);
            }

            // 6. Duplicate pending operation rejected + locked database rejected during Apply
            await using (var db = CreateFileContext(activePath, pooling: false))
            {
                var svc = await CreateMaintenanceAsync(db, null);
                var prepared = await svc.PrepareResetAsync(
                    new DatabaseResetRequest(DatabaseResetModes.Empty, DatabaseMaintenanceService.ResetConfirmation));
                Assert.True(prepared.RequiresRestart);

                var duplicateEx = await Assert.ThrowsAsync<ValidationException>(() =>
                    svc.PrepareResetAsync(
                        new DatabaseResetRequest(DatabaseResetModes.Empty, DatabaseMaintenanceService.ResetConfirmation)));
                Assert.Contains("already prepared", duplicateEx.Message, StringComparison.OrdinalIgnoreCase);
            }

            await using (var lockHolder = new SqliteConnection(new SqliteConnectionStringBuilder
            {
                DataSource = activePath,
                Mode = SqliteOpenMode.ReadWrite,
                Pooling = false
            }.ToString()))
            {
                await lockHolder.OpenAsync();
                await using var lockCmd = lockHolder.CreateCommand();
                lockCmd.CommandText = "BEGIN EXCLUSIVE;";
                await lockCmd.ExecuteNonQueryAsync();

                var lockedEx = Assert.Throws<InvalidOperationException>(() =>
                    PendingDatabaseOperationApplier.Apply(
                        activePath,
                        loggerFactory.CreateLogger("LockedDbTest")));
                Assert.Contains("in use", lockedEx.Message, StringComparison.OrdinalIgnoreCase);
            }
        }
        finally
        {
            DeleteTempDirectory(directory);
        }
    }

    private static AppDbContext CreateFileContext(string databasePath, bool pooling = false)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(DatabasePathProvider.CreateConnectionString(databasePath, pooling: pooling))
            .Options;
        return new AppDbContext(options);
    }

    private static async Task InitializeSchemaAsync(AppDbContext context, ILoggerFactory loggerFactory)
    {
        await context.Database.MigrateAsync();
        await new LookupSeedService(context, loggerFactory.CreateLogger<LookupSeedService>()).SeedAsync();
        await new TaskListService(context).EnsureDefaultListAsync();
    }

    private static TaskService CreateTaskService(
        AppDbContext context,
        ILoggerFactory loggerFactory,
        TimeProvider? timeProvider = null)
    {
        var htmlSanitizer = new HtmlSanitizerService();
        var lifecycle = new TaskLifecycleService(
            context,
            loggerFactory.CreateLogger<TaskLifecycleService>(),
            htmlSanitizer);
        var listService = new TaskListService(context);
        return new TaskService(context, lifecycle, listService, htmlSanitizer, timeProvider);
    }

    private static ServiceProvider BuildBridgeServices(string databasePath, string preferencesPath)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<AppDbContext>(options =>
            options.UseSqlite(DatabasePathProvider.CreateConnectionString(databasePath, pooling: false)));
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<HtmlSanitizerService>();
        services.AddSingleton<IAppPreferencePathProvider>(new FixedPreferencePathProvider(preferencesPath));
        services.AddScoped<LookupSeedService>();
        services.AddScoped<TaskLifecycleService>();
        services.AddScoped<TaskListService>();
        services.AddScoped<TaskService>();
        services.AddScoped<TaskAttachmentService>();
        services.AddScoped<TaskChecklistService>();
        services.AddScoped<TaskRelationService>();
        services.AddScoped<AppPreferenceService>();
        services.AddScoped<ImageService>();
        services.AddSingleton<ApplicationCommandService>();
        services.AddSingleton<BridgeMessageHandler>();
        return services.BuildServiceProvider();
    }

    private static string CreateTempDirectory()
    {
        var path = Path.Combine(Path.GetTempPath(), "Okf-Todo.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        return path;
    }

    private static void DeleteTempDirectory(string path)
    {
        SqliteConnection.ClearAllPools();
        for (var attempt = 1; attempt <= 5 && Directory.Exists(path); attempt++)
        {
            try
            {
                Directory.Delete(path, recursive: true);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException && attempt < 5)
            {
                Thread.Sleep(150);
            }
        }
    }

    private sealed class FixedPreferencePathProvider(string path) : IAppPreferencePathProvider
    {
        public string GetPreferencesPath() => path;
    }

    private sealed class FixedBackupPicker(string? destinationPath) : IBackupDestinationPicker
    {
        public Task<string?> PickAsync(
            string suggestedFileName,
            string? initialDirectory,
            CancellationToken cancellationToken) => Task.FromResult(destinationPath);
    }

    private sealed class FixedRestorePicker(string? sourcePath) : IDatabaseRestoreSourcePicker
    {
        public Task<string?> PickAsync(
            string? initialDirectory,
            CancellationToken cancellationToken) => Task.FromResult(sourcePath);
    }
}
