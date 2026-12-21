using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Photino.Okf_Todo.Bridge;
using Photino.Okf_Todo.Data;
using Photino.Okf_Todo.Services;

namespace Okf_Todo.Tests;

public sealed class NegativePathServiceAndMsbuildTests
{
    [Fact]
    public async Task DatabaseMaintenanceService_RejectsCorruptForeignInMemoryCancelledAndInvalidResetInputs_WithoutLeakingStagingFiles()
    {
        var directory = CreateTempDirectory();
        var activePath = Path.Combine(directory, "okf-todo.db");
        var preferencesPath = Path.Combine(directory, "preferences.json");

        try
        {
            using var loggerFactory = LoggerFactory.Create(_ => { });
            await using (var initContext = CreateFileContext(activePath))
            {
                await InitializeSchemaAsync(initContext, loggerFactory);
            }

            // 1. Cancelled picker (null and whitespace) leaves zero staging files, markers, or safety backups.
            foreach (var cancelledSelection in new string?[] { null, string.Empty, "   " })
            {
                await using var db = CreateFileContext(activePath);
                var svc = CreateMaintenanceService(db, preferencesPath, cancelledSelection, loggerFactory);
                var result = await svc.PrepareRestoreAsync();
                Assert.True(result.Cancelled);
                Assert.False(result.RequiresRestart);
                AssertNoPendingOrSafetyArtifacts(directory);
            }

            // 2. Non-SQLite text file, zero-byte file, and truncated SQLite header file all map to ValidationException
            // on "sourcePath", return ValidationFailed (never UnexpectedError) through BridgeMessageHandler,
            // and clean up staging files.
            var plainTextPath = Path.Combine(directory, "notes.txt");
            await File.WriteAllTextAsync(plainTextPath, "This is plain text, not SQLite.");

            var zeroBytePath = Path.Combine(directory, "empty.db");
            await File.WriteAllBytesAsync(zeroBytePath, []);

            var truncatedSqlitePath = Path.Combine(directory, "truncated-header.db");
            var truncatedBytes = new byte[48];
            Encoding.ASCII.GetBytes("SQLite format 3\0").CopyTo(truncatedBytes, 0);
            RandomNumberGenerator.Fill(truncatedBytes.AsSpan(16));
            await File.WriteAllBytesAsync(truncatedSqlitePath, truncatedBytes);

            foreach (var invalidCandidate in new[] { plainTextPath, zeroBytePath, truncatedSqlitePath })
            {
                await using (var db = CreateFileContext(activePath))
                {
                    var svc = CreateMaintenanceService(db, preferencesPath, invalidCandidate, loggerFactory);
                    var ex = await Assert.ThrowsAsync<ValidationException>(() => svc.PrepareRestoreAsync());
                    Assert.Equal("sourcePath", ex.Field);
                }

                using var bridgeServices = BuildBridgeServices(activePath, preferencesPath, invalidCandidate);
                var bridge = bridgeServices.GetRequiredService<BridgeMessageHandler>();
                var responseJson = await bridge.HandleAsync(
                    """{"messageId":"restore-corrupt","type":"database.restore.prepare","payload":{}}""");
                using var responseDoc = JsonDocument.Parse(responseJson);
                Assert.False(responseDoc.RootElement.GetProperty("ok").GetBoolean(), responseJson);
                Assert.Equal(
                    "ValidationFailed",
                    responseDoc.RootElement.GetProperty("error").GetProperty("code").GetString());

                AssertNoPendingOrSafetyArtifacts(directory);
            }

            // 3. Valid SQLite database from a different application (passes BackupDatabase + PRAGMA quick_check,
            // but lacks TaskItems) is rejected with ValidationException("sourcePath").
            var foreignSqlitePath = Path.Combine(directory, "foreign-app.sqlite");
            await using (var foreignConn = new SqliteConnection(
                new SqliteConnectionStringBuilder { DataSource = foreignSqlitePath, Pooling = false }.ToString()))
            {
                await foreignConn.OpenAsync();
                await using var cmd = foreignConn.CreateCommand();
                cmd.CommandText = "CREATE TABLE ExternalNotes (Id INTEGER PRIMARY KEY, Body TEXT NOT NULL); INSERT INTO ExternalNotes (Body) VALUES ('hello');";
                await cmd.ExecuteNonQueryAsync();
            }

            await using (var db = CreateFileContext(activePath))
            {
                var svc = CreateMaintenanceService(db, preferencesPath, foreignSqlitePath, loggerFactory);
                var ex = await Assert.ThrowsAsync<ValidationException>(() => svc.PrepareRestoreAsync());
                Assert.Equal("sourcePath", ex.Field);
                Assert.Contains("not an OKF Todo database", ex.Message, StringComparison.OrdinalIgnoreCase);
            }
            AssertNoPendingOrSafetyArtifacts(directory);

            // 4. In-memory (:memory:) database is rejected for both PrepareRestoreAsync and PrepareResetAsync.
            var validBackupPath = Path.Combine(directory, "valid-backup.db");
            File.Copy(activePath, validBackupPath);
            await using (var inMemoryConnection = new SqliteConnection("Data Source=:memory:"))
            {
                await inMemoryConnection.OpenAsync();
                var inMemoryOptions = new DbContextOptionsBuilder<AppDbContext>()
                    .UseSqlite(inMemoryConnection)
                    .Options;
                await using var inMemoryDb = new AppDbContext(inMemoryOptions);
                await inMemoryDb.Database.MigrateAsync();

                var svc = CreateMaintenanceService(inMemoryDb, preferencesPath, validBackupPath, loggerFactory);
                var restoreEx = await Assert.ThrowsAsync<ValidationException>(() => svc.PrepareRestoreAsync());
                Assert.Equal("database", restoreEx.Field);

                var resetEx = await Assert.ThrowsAsync<ValidationException>(() =>
                    svc.PrepareResetAsync(new DatabaseResetRequest(DatabaseResetModes.Empty, DatabaseMaintenanceService.ResetConfirmation)));
                Assert.Equal("database", resetEx.Field);
            }

            // 5. Invalid reset confirmation and invalid reset mode fail cleanly before creating staging files.
            await using (var db = CreateFileContext(activePath))
            {
                var svc = CreateMaintenanceService(db, preferencesPath, null, loggerFactory);

                foreach (var badConfirmation in new string?[] { null, "", "   ", "DELETE", "RESET" })
                {
                    var ex = await Assert.ThrowsAsync<ValidationException>(() =>
                        svc.PrepareResetAsync(new DatabaseResetRequest(DatabaseResetModes.Empty, badConfirmation)));
                    Assert.Equal("confirmation", ex.Field);
                }

                foreach (var badMode in new string?[] { null, "", "   ", "FULL", "DEFAULT" })
                {
                    var ex = await Assert.ThrowsAsync<ValidationException>(() =>
                        svc.PrepareResetAsync(new DatabaseResetRequest(badMode, DatabaseMaintenanceService.ResetConfirmation)));
                    Assert.Equal("mode", ex.Field);
                }
            }
            AssertNoPendingOrSafetyArtifacts(directory);

            // 6. When a reset is already prepared, PrepareRestoreAsync also refuses to overwrite the pending operation.
            await using (var db = CreateFileContext(activePath))
            {
                var svc = CreateMaintenanceService(db, preferencesPath, validBackupPath, loggerFactory);
                var prepared = await svc.PrepareResetAsync(
                    new DatabaseResetRequest(DatabaseResetModes.Empty, DatabaseMaintenanceService.ResetConfirmation));
                Assert.True(prepared.RequiresRestart);

                var secondRestoreEx = await Assert.ThrowsAsync<ValidationException>(() => svc.PrepareRestoreAsync());
                Assert.Equal("database", secondRestoreEx.Field);
                Assert.Contains("already prepared", secondRestoreEx.Message, StringComparison.OrdinalIgnoreCase);
            }
        }
        finally
        {
            DeleteTempDirectory(directory);
        }
    }

    [Fact]
    public async Task PendingDatabaseOperationApplier_RejectsMalformedJsonNullOrTraversalFilenamesAndMissingStage_PreservingActiveDatabase()
    {
        var directory = CreateTempDirectory();
        var activePath = Path.Combine(directory, "okf-todo.db");
        var markerPath = Path.Combine(directory, ".okf-todo.pending-operation.json");

        try
        {
            using var loggerFactory = LoggerFactory.Create(_ => { });
            var logger = loggerFactory.CreateLogger("PendingApplierTests");
            await using (var initContext = CreateFileContext(activePath))
            {
                await InitializeSchemaAsync(initContext, loggerFactory);
            }
            SqliteConnection.ClearAllPools();
            var activeBytesBefore = await File.ReadAllBytesAsync(activePath);

            string[] invalidMarkers =
            [
                "{not-valid-json",
                "null",
                """{"stagingFileName":null,"operation":"RESTORE","preparedAtUtc":"2026-12-20T00:00:00Z"}""",
                """{"stagingFileName":"","operation":"RESTORE","preparedAtUtc":"2026-12-20T00:00:00Z"}""",
                """{"stagingFileName":"../.okf-todo.pending-escape.db","operation":"RESTORE","preparedAtUtc":"2026-12-20T00:00:00Z"}""",
                """{"stagingFileName":"sub/.okf-todo.pending-escape.db","operation":"RESTORE","preparedAtUtc":"2026-12-20T00:00:00Z"}""",
                """{"stagingFileName":"ordinary-file.db","operation":"RESTORE","preparedAtUtc":"2026-12-20T00:00:00Z"}""",
                """{"stagingFileName":".okf-todo.pending-12345.txt","operation":"RESTORE","preparedAtUtc":"2026-12-20T00:00:00Z"}"""
            ];

            foreach (var markerContent in invalidMarkers)
            {
                await File.WriteAllTextAsync(markerPath, markerContent);
                Assert.Throws<InvalidDataException>(() => PendingDatabaseOperationApplier.Apply(activePath, logger));
                Assert.Equal(activeBytesBefore, await File.ReadAllBytesAsync(activePath));
            }

            await File.WriteAllTextAsync(
                markerPath,
                """{"stagingFileName":".okf-todo.pending-missing.db","operation":"RESTORE","preparedAtUtc":"2026-12-20T00:00:00Z"}""");
            Assert.Throws<FileNotFoundException>(() => PendingDatabaseOperationApplier.Apply(activePath, logger));
            Assert.Equal(activeBytesBefore, await File.ReadAllBytesAsync(activePath));
        }
        finally
        {
            DeleteTempDirectory(directory);
        }
    }

    [Fact]
    public async Task TaskAttachmentService_EnforcesExact25MbBoundaryLineWrappedBase64CrossPlatformFilenamesAndTaskLifecycleGuards()
    {
        var directory = CreateTempDirectory();
        var databasePath = Path.Combine(directory, "attachment-negative.db");

        try
        {
            using var loggerFactory = LoggerFactory.Create(_ => { });
            await using var db = CreateFileContext(databasePath);
            await InitializeSchemaAsync(db, loggerFactory);

            var lifecycle = new TaskLifecycleService(
                db,
                loggerFactory.CreateLogger<TaskLifecycleService>(),
                new HtmlSanitizerService());
            var listService = new TaskListService(db);
            var taskService = new TaskService(db, lifecycle, listService);
            var attachmentService = new TaskAttachmentService(db);

            var taskA = await taskService.CreateAsync(
                new TaskSaveRequest(null, "Task A", "REQUEST", null, "MARKDOWN", "NORMAL", null, null, null, null),
                CancellationToken.None);
            var taskB = await taskService.CreateAsync(
                new TaskSaveRequest(null, "Task B", "REQUEST", null, "MARKDOWN", "NORMAL", null, null, null, null),
                CancellationToken.None);

            // 1. Exact 25 MB (26,214,400 bytes) with MIME line breaks (\r\n every 76 chars) exercises
            // ExceedsPreDecodeBase64Limit's non-whitespace counting loop, succeeds, and round-trips bit-for-bit.
            const int exactMaxBytes = 25 * 1024 * 1024;
            var exactMaxPayload = new byte[exactMaxBytes];
            exactMaxPayload[0] = 0x4F;
            exactMaxPayload[exactMaxBytes / 2] = 0x4B;
            exactMaxPayload[exactMaxBytes - 1] = 0x46;
            var expectedSha256 = Convert.ToHexString(SHA256.HashData(exactMaxPayload)).ToLowerInvariant();
            var mimeWrappedBase64 = Convert.ToBase64String(exactMaxPayload, Base64FormattingOptions.InsertLineBreaks);

            var afterExactMax = await attachmentService.CreateAsync(
                new TaskAttachmentCreateRequest(taskA.Id, "exact-25mb.bin", "application/octet-stream", mimeWrappedBase64, "Boundary check"),
                CancellationToken.None);
            var exactMaxDto = Assert.Single(afterExactMax);
            Assert.Equal(exactMaxBytes, exactMaxDto.FileSize);

            var storedRow = await db.TaskAttachments.AsNoTracking().SingleAsync(item => item.Id == exactMaxDto.Id);
            Assert.Equal(expectedSha256, storedRow.Sha256Hash);

            var downloadedExactMax = await attachmentService.GetAsync(exactMaxDto.Id, CancellationToken.None);
            Assert.Equal(exactMaxPayload, Convert.FromBase64String(downloadedExactMax.Base64Data));

            await attachmentService.DeleteAsync(
                new TaskAttachmentDeleteRequest(taskA.Id, exactMaxDto.Id),
                CancellationToken.None);
            Assert.Empty(await attachmentService.ListAsync(taskA.Id, CancellationToken.None));

            // 2. 25 MB + 1 byte (26,214,401 bytes: same Base64 length 34,952,536, caught post-decode) and
            // 25 MB + 3 bytes (26,214,403 bytes: 34,952,540 Base64 chars, caught pre-decode) and
            // excessive whitespace padding (> MaximumRawBase64Length) all fail with ValidationException("base64Data").
            var plusOneByteBase64 = Convert.ToBase64String(new byte[exactMaxBytes + 1]);
            var plusThreeBytesBase64 = Convert.ToBase64String(new byte[exactMaxBytes + 3]);
            var excessiveWhitespaceBase64 = "SGVsbG8=" + new string(' ', 38_000_000);

            foreach (var oversizedBase64 in new[] { plusOneByteBase64, plusThreeBytesBase64, excessiveWhitespaceBase64 })
            {
                var ex = await Assert.ThrowsAsync<ValidationException>(() =>
                    attachmentService.CreateAsync(
                        new TaskAttachmentCreateRequest(taskA.Id, "too-big.bin", "application/octet-stream", oversizedBase64, null),
                        CancellationToken.None));
                Assert.Equal("base64Data", ex.Field);
                Assert.Contains("25 MB", ex.Message, StringComparison.Ordinal);
            }

            // 3. Cross-platform slash normalization & filename validation (including control characters).
            var winTraversal = await attachmentService.CreateAsync(
                new TaskAttachmentCreateRequest(taskA.Id, @"..\..\win\folder\win-trace.log", "text/plain", "SGVsbG8=", null),
                CancellationToken.None);
            Assert.Contains(winTraversal, item => item.FileName == "win-trace.log");

            var zeroByteValid = await attachmentService.CreateAsync(
                new TaskAttachmentCreateRequest(taskA.Id, "empty.txt", "text/plain", string.Empty, null),
                CancellationToken.None);
            Assert.Contains(zeroByteValid, item => item.FileName == "empty.txt" && item.FileSize == 0);

            string?[] invalidFileNames =
            [
                null,
                string.Empty,
                "   ",
                ".",
                "..",
                "trailing-slash/",
                @"trailing-backslash\",
                "null\0byte.txt",
                "line\nbreak.txt",
                "carriage\rreturn.txt",
                "tab\tchar.txt"
            ];

            foreach (var badName in invalidFileNames)
            {
                var ex = await Assert.ThrowsAsync<ValidationException>(() =>
                    attachmentService.CreateAsync(
                        new TaskAttachmentCreateRequest(taskA.Id, badName!, "text/plain", "SGVsbG8=", null),
                        CancellationToken.None));
                Assert.Equal("fileName", ex.Field);
            }

            // 4. Malformed Base64 fails cleanly without appending ATTACHMENT_ADDED history.
            var logCountBeforeMalformed = await db.TaskLogEntries.CountAsync(entry => entry.TaskId == taskA.Id);
            foreach (var badBase64 in new string?[] { null, "abc", "===", "SGVsbG8=!" })
            {
                var ex = await Assert.ThrowsAsync<ValidationException>(() =>
                    attachmentService.CreateAsync(
                        new TaskAttachmentCreateRequest(taskA.Id, "corrupt.bin", "application/octet-stream", badBase64!, null),
                        CancellationToken.None));
                Assert.Equal("base64Data", ex.Field);
            }
            Assert.Equal(logCountBeforeMalformed, await db.TaskLogEntries.CountAsync(entry => entry.TaskId == taskA.Id));

            // 5. Missing task, missing attachment, cross-task delete mismatch, and Trash lifecycle rules.
            var missingListEx = await Assert.ThrowsAsync<ValidationException>(() =>
                attachmentService.ListAsync(999_999, CancellationToken.None));
            Assert.Equal("taskId", missingListEx.Field);

            var missingCreateEx = await Assert.ThrowsAsync<ValidationException>(() =>
                attachmentService.CreateAsync(
                    new TaskAttachmentCreateRequest(999_999, "orphan.txt", "text/plain", "SGVsbG8=", null),
                    CancellationToken.None));
            Assert.Equal("taskId", missingCreateEx.Field);

            var missingGetEx = await Assert.ThrowsAsync<ValidationException>(() =>
                attachmentService.GetAsync(999_999, CancellationToken.None));
            Assert.Equal("attachmentId", missingGetEx.Field);

            var taskAAttachmentId = winTraversal.First(item => item.FileName == "win-trace.log").Id;

            // Attempt to delete Task A's attachment while passing Task B's TaskId -> rejected without deleting!
            var crossTaskDeleteEx = await Assert.ThrowsAsync<ValidationException>(() =>
                attachmentService.DeleteAsync(
                    new TaskAttachmentDeleteRequest(taskB.Id, taskAAttachmentId),
                    CancellationToken.None));
            Assert.Equal("attachmentId", crossTaskDeleteEx.Field);
            Assert.NotNull(await attachmentService.GetAsync(taskAAttachmentId, CancellationToken.None));

            // Move Task A to Trash: read-only ListAsync + GetAsync remain allowed, mutations CreateAsync + DeleteAsync fail.
            await taskService.MoveToTrashAsync(new TaskIdsRequest([taskA.Id]), CancellationToken.None);

            var trashedList = await attachmentService.ListAsync(taskA.Id, CancellationToken.None);
            Assert.Contains(trashedList, item => item.Id == taskAAttachmentId);
            var trashedDownload = await attachmentService.GetAsync(taskAAttachmentId, CancellationToken.None);
            Assert.Equal("win-trace.log", trashedDownload.FileName);

            var trashedCreateEx = await Assert.ThrowsAsync<ValidationException>(() =>
                attachmentService.CreateAsync(
                    new TaskAttachmentCreateRequest(taskA.Id, "blocked.txt", "text/plain", "SGVsbG8=", null),
                    CancellationToken.None));
            Assert.Equal("taskId", trashedCreateEx.Field);
            Assert.Contains("Trash", trashedCreateEx.Message, StringComparison.OrdinalIgnoreCase);

            var trashedDeleteEx = await Assert.ThrowsAsync<ValidationException>(() =>
                attachmentService.DeleteAsync(
                    new TaskAttachmentDeleteRequest(taskA.Id, taskAAttachmentId),
                    CancellationToken.None));
            Assert.Equal("taskId", trashedDeleteEx.Field);
            Assert.Contains("Trash", trashedDeleteEx.Message, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            DeleteTempDirectory(directory);
        }
    }

    [Fact]
    public async Task MsBuildDefaultItemExcludes_IncludesArtifactsGlobAcrossProjects()
    {
        var repoRoot = FindRepoRoot();
        var propsPath = Path.Combine(repoRoot, "Directory.Build.props");
        Assert.True(File.Exists(propsPath), $"Expected '{propsPath}' to exist.");

        var propsXml = await File.ReadAllTextAsync(propsPath);
        Assert.Contains(@"artifacts\**", propsXml, StringComparison.Ordinal);

        string[] projectPaths =
        [
            Path.Combine(repoRoot, "Okf-Todo", "Okf-Todo.csproj"),
            Path.Combine(repoRoot, "Okf-Todo.Tests", "Okf-Todo.Tests.csproj"),
            Path.Combine(repoRoot, "Okf-Todo.InstalledContractTests", "Okf-Todo.InstalledContractTests.csproj")
        ];

        foreach (var projectPath in projectPaths)
        {
            var startInfo = new ProcessStartInfo
            {
                FileName = "dotnet",
                WorkingDirectory = repoRoot,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            startInfo.ArgumentList.Add("msbuild");
            startInfo.ArgumentList.Add(projectPath);
            startInfo.ArgumentList.Add("-nologo");
            startInfo.ArgumentList.Add("-getProperty:DefaultItemExcludes");

            using var process = Process.Start(startInfo)
                ?? throw new InvalidOperationException("Could not start dotnet msbuild.");
            var stdout = await process.StandardOutput.ReadToEndAsync();
            var stderr = await process.StandardError.ReadToEndAsync();
            await process.WaitForExitAsync();

            Assert.True(process.ExitCode == 0, $"dotnet msbuild failed for '{projectPath}': {stderr}");
            Assert.Contains("artifacts", stdout, StringComparison.OrdinalIgnoreCase);
        }
    }

    private static void AssertNoPendingOrSafetyArtifacts(string databaseDirectory)
    {
        Assert.Empty(Directory.GetFiles(databaseDirectory, ".okf-todo.pending-*"));
        var safetyDir = Path.Combine(databaseDirectory, "SafetyBackups");
        if (Directory.Exists(safetyDir))
        {
            Assert.Empty(Directory.GetFiles(safetyDir));
        }
    }

    private static AppDbContext CreateFileContext(string databasePath)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(DatabasePathProvider.CreateConnectionString(databasePath, pooling: false))
            .Options;
        return new AppDbContext(options);
    }

    private static async Task InitializeSchemaAsync(AppDbContext context, ILoggerFactory loggerFactory)
    {
        await context.Database.MigrateAsync();
        await new LookupSeedService(context, loggerFactory.CreateLogger<LookupSeedService>()).SeedAsync();
        await new TaskListService(context).EnsureDefaultListAsync();
    }

    private static DatabaseMaintenanceService CreateMaintenanceService(
        AppDbContext dbContext,
        string preferencesPath,
        string? restoreSourcePath,
        ILoggerFactory loggerFactory)
    {
        var preferenceService = new AppPreferenceService(
            dbContext,
            new FixedPreferencePathProvider(preferencesPath),
            loggerFactory.CreateLogger<AppPreferenceService>());
        var backupService = new DatabaseBackupService(
            dbContext,
            new NullBackupPicker(),
            preferenceService,
            loggerFactory.CreateLogger<DatabaseBackupService>());
        return new DatabaseMaintenanceService(
            dbContext,
            new FixedRestoreSourcePicker(restoreSourcePath),
            preferenceService,
            backupService,
            loggerFactory,
            loggerFactory.CreateLogger<DatabaseMaintenanceService>());
    }

    private static ServiceProvider BuildBridgeServices(
        string databasePath,
        string preferencesPath,
        string? restoreSourcePath)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<AppDbContext>(options =>
            options.UseSqlite(DatabasePathProvider.CreateConnectionString(databasePath, pooling: false)));
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<HtmlSanitizerService>();
        services.AddSingleton<IAppPreferencePathProvider>(new FixedPreferencePathProvider(preferencesPath));
        services.AddSingleton<IBackupDestinationPicker, NullBackupPicker>();
        services.AddSingleton<IDatabaseRestoreSourcePicker>(new FixedRestoreSourcePicker(restoreSourcePath));
        services.AddScoped<AppPreferenceService>();
        services.AddScoped<DatabaseBackupService>();
        services.AddScoped<DatabaseMaintenanceService>();
        services.AddSingleton<ApplicationCommandService>();
        services.AddSingleton<BridgeMessageHandler>();
        return services.BuildServiceProvider();
    }

    private static string FindRepoRoot()
    {
        var current = new DirectoryInfo(AppContext.BaseDirectory);
        while (current is not null)
        {
            if (File.Exists(Path.Combine(current.FullName, "AGENTS.md")) &&
                File.Exists(Path.Combine(current.FullName, "Okf-Todo", "Okf-Todo.csproj")))
            {
                return current.FullName;
            }

            current = current.Parent;
        }

        throw new DirectoryNotFoundException("Could not locate repository root from test base directory.");
    }

    private static string CreateTempDirectory()
    {
        var path = Path.Combine(
            Path.GetTempPath(),
            "Okf-Todo.NegativeTests",
            Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        return path;
    }

    private static void DeleteTempDirectory(string path)
    {
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(path))
        {
            Directory.Delete(path, recursive: true);
        }
    }

    private sealed class FixedPreferencePathProvider(string path) : IAppPreferencePathProvider
    {
        public string GetPreferencesPath() => path;
    }

    private sealed class NullBackupPicker : IBackupDestinationPicker
    {
        public Task<string?> PickAsync(
            string suggestedFileName,
            string? initialDirectory,
            CancellationToken cancellationToken) => Task.FromResult<string?>(null);
    }

    private sealed class FixedRestoreSourcePicker(string? sourcePath) : IDatabaseRestoreSourcePicker
    {
        public Task<string?> PickAsync(
            string? initialDirectory,
            CancellationToken cancellationToken) => Task.FromResult(sourcePath);
    }
}
