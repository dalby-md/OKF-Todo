using System.Drawing;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Photino.Okf_Todo;
using Photino.Okf_Todo.Data;
using Photino.Okf_Todo.Services;

namespace Okf_Todo.Tests;

public sealed class Section27BackendAndWindowHardeningTests
{
    [Fact]
    public async Task TaskRelationService_AllowsRemovingRelationFromActiveTaskWhenTargetIsInTrashAndBlocksFromTrashSide()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        using var services = BuildServices(connection);

        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var loggerFactory = scope.ServiceProvider.GetRequiredService<ILoggerFactory>();
        await InitializeSchemaAsync(db, loggerFactory);

        var taskService = scope.ServiceProvider.GetRequiredService<TaskService>();
        var relationService = scope.ServiceProvider.GetRequiredService<TaskRelationService>();
        var commandService = scope.ServiceProvider.GetRequiredService<ApplicationCommandService>();

        var activeTask = await taskService.CreateAsync(
            new TaskSaveRequest(null, "Active task A", "REQUEST", null, "MARKDOWN", "NORMAL", null, null, null, null),
            CancellationToken.None);
        var trashedPeer = await taskService.CreateAsync(
            new TaskSaveRequest(null, "Soon trashed task B", "REQUEST", null, "MARKDOWN", "NORMAL", null, null, null, null),
            CancellationToken.None);

        var createdRelations = await relationService.CreateAsync(
            new TaskRelationCreateRequest(activeTask.Id, trashedPeer.Id, "BLOCKS"),
            CancellationToken.None);
        var relationId = Assert.Single(createdRelations).Id;

        await taskService.MoveToTrashAsync(new TaskIdsRequest([trashedPeer.Id]), CancellationToken.None);

        // Editing from inside Trash (requesting taskId == trashedPeer.Id) must remain blocked.
        await Assert.ThrowsAsync<ValidationException>(() =>
            relationService.DeleteAsync(
                new TaskRelationDeleteRequest(trashedPeer.Id, relationId),
                CancellationToken.None));

        // Removing the stale relationship from Active task A (including via ApplicationCommandService / MCP path) succeeds.
        var payload = JsonSerializer.SerializeToElement(new
        {
            taskId = activeTask.Id,
            relationId
        });
        var remaining = (IReadOnlyCollection<TaskRelationDto>)await commandService.ExecuteAsync(
            new ApplicationCommand("task.relation.delete", payload),
            CancellationToken.None);
        Assert.Empty(remaining);

        var timelineA = await taskService.GetTimelineAsync(new TaskTimelineRequest(activeTask.Id), CancellationToken.None);
        Assert.Contains(timelineA, item => item.LogTypeCode == "RELATION_REMOVED");
    }

    [Fact]
    public async Task InactiveLookups_CannotBeAssignedToNewOrChangedFieldsButRemainValidWhenUnchangedOnExistingTasks()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        using var loggerFactory = LoggerFactory.Create(_ => { });
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
        await using var db = new AppDbContext(options);
        await InitializeSchemaAsync(db, loggerFactory);

        var service = CreateTaskService(db, loggerFactory);

        // Create custom active type & priority, assign them to an existing task, then deactivate both
        // (plus deactivate an unused TaskSource).
        await service.CreateLookupAsync(
            new LookupCreateRequest("taskTypes", "LEGACY_TYPE", "Legacy type", null, 95, true, false, "#112233", "#ffffff"),
            CancellationToken.None);
        await service.CreateLookupAsync(
            new LookupCreateRequest("taskPriorities", "LEGACY_PRIO", "Legacy priority", null, 95, true, false, "#332211", "#ffffff"),
            CancellationToken.None);

        var existingTask = await service.CreateAsync(
            new TaskSaveRequest(
                null,
                "Historical task with soon-inactive lookups",
                "LEGACY_TYPE",
                "<p>Initial</p>",
                "HTML",
                "LEGACY_PRIO",
                "EMAIL",
                null,
                null,
                null),
            CancellationToken.None);

        await service.UpdateLookupAsync(
            new LookupUpdateRequest("taskTypes", "LEGACY_TYPE", "Legacy type", null, 95, IsActive: false, IsSelected: false, "#112233", "#ffffff"),
            CancellationToken.None);
        await service.UpdateLookupAsync(
            new LookupUpdateRequest("taskPriorities", "LEGACY_PRIO", "Legacy priority", null, 95, IsActive: false, IsSelected: false, "#332211", "#ffffff"),
            CancellationToken.None);

        var deactivatedSource = await db.TaskSources.FirstAsync(source => source.Code != "EMAIL");
        var deactivatedSourceCode = deactivatedSource.Code;
        deactivatedSource.IsActive = false;
        await db.SaveChangesAsync();

        // 1. New tasks cannot select inactive TaskType, TaskPriority, or TaskSource (DATA_MODEL.md line 48).
        await Assert.ThrowsAsync<ValidationException>(() =>
            service.CreateAsync(
                new TaskSaveRequest(null, "New with inactive type", "LEGACY_TYPE", null, "HTML", "NORMAL", null, null, null, null),
                CancellationToken.None));
        await Assert.ThrowsAsync<ValidationException>(() =>
            service.CreateAsync(
                new TaskSaveRequest(null, "New with inactive priority", "REQUEST", null, "HTML", "LEGACY_PRIO", null, null, null, null),
                CancellationToken.None));
        await Assert.ThrowsAsync<ValidationException>(() =>
            service.CreateAsync(
                new TaskSaveRequest(null, "New with inactive source", "REQUEST", null, "HTML", "NORMAL", deactivatedSourceCode, null, null, null),
                CancellationToken.None));

        // 2. Another active task cannot be switched to an inactive TaskType, TaskPriority, or TaskSource.
        var otherActive = await service.CreateAsync(
            new TaskSaveRequest(null, "Normal task", "REQUEST", null, "HTML", "NORMAL", null, null, null, null),
            CancellationToken.None);

        await Assert.ThrowsAsync<ValidationException>(() =>
            service.UpdateAsync(
                new TaskSaveRequest(otherActive.Id, "Switch type", "LEGACY_TYPE", null, "HTML", "NORMAL", null, null, null, null),
                CancellationToken.None));
        await Assert.ThrowsAsync<ValidationException>(() =>
            service.UpdateAsync(
                new TaskSaveRequest(otherActive.Id, "Switch prio", "REQUEST", null, "HTML", "LEGACY_PRIO", null, null, null, null),
                CancellationToken.None));
        await Assert.ThrowsAsync<ValidationException>(() =>
            service.UpdateAsync(
                new TaskSaveRequest(otherActive.Id, "Switch source", "REQUEST", null, "HTML", "NORMAL", deactivatedSourceCode, null, null, null),
                CancellationToken.None));

        // 3. Existing task ALREADY holding LEGACY_TYPE and LEGACY_PRIO remains valid when editing Title/Body (DATA_MODEL.md line 52).
        var updatedExisting = await service.UpdateAsync(
            new TaskSaveRequest(
                existingTask.Id,
                "Updated title while keeping historical lookups",
                "LEGACY_TYPE",
                "<p>Updated body</p>",
                "HTML",
                "LEGACY_PRIO",
                "EMAIL",
                null,
                null,
                null),
            CancellationToken.None);
        Assert.Equal("Updated title while keeping historical lookups", updatedExisting.Title);
        Assert.Equal("LEGACY_TYPE", updatedExisting.TaskTypeCode);
        Assert.Equal("LEGACY_PRIO", updatedExisting.TaskPriorityCode);
    }

    [Fact]
    public async Task TaskServiceListAsync_RejectsInvalidViewNamesAndNonPositiveTaskListIds()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        using var loggerFactory = LoggerFactory.Create(_ => { });
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
        await using var db = new AppDbContext(options);
        await InitializeSchemaAsync(db, loggerFactory);

        var service = CreateTaskService(db, loggerFactory);

        var invalidView = await Assert.ThrowsAsync<ValidationException>(() =>
            service.ListAsync(new TaskListRequest("cancelled"), CancellationToken.None));
        Assert.Equal("view", invalidView.Field);

        var zeroListId = await Assert.ThrowsAsync<ValidationException>(() =>
            service.ListAsync(new TaskListRequest("active", TaskListId: 0), CancellationToken.None));
        Assert.Equal("taskListId", zeroListId.Field);

        var negativeListId = await Assert.ThrowsAsync<ValidationException>(() =>
            service.ListAsync(new TaskListRequest("active", TaskListId: -3), CancellationToken.None));
        Assert.Equal("taskListId", negativeListId.Field);

        string?[] validViews =
        [
            null, "active", "ready", "starred", "attention", "actnow",
            "urgent", "waiting", "overdue", "completed", "all", "trash"
        ];
        foreach (var validView in validViews)
        {
            var result = await service.ListAsync(new TaskListRequest(validView), CancellationToken.None);
            Assert.NotNull(result);
        }
    }

    [Fact]
    public async Task StartupWindowPlacementAndLifetime_PreserveMaximizedMonitorAndRestoreBoundsAndMarshalCloseViaInvoke()
    {
        // 1. Maximized window WITH saved restore bounds & secondary-monitor coordinates applies Size & Location BEFORE maximizing,
        // without calling Center() (which would snap back to primary monitor).
        var secondaryMonitorMaximized = new WindowPreferenceDto(2200, 120, 1440, 900, IsMaximized: true);
        Assert.Equal(new Size(1440, 900), Program.GetStartupWindowSize(secondaryMonitorMaximized));

        var steps = new List<string>();
        Program.ApplyStartupWindowPlacement(
            secondaryMonitorMaximized,
            location => steps.Add($"location:{location.X},{location.Y}"),
            () => steps.Add("center"),
            maximized => steps.Add($"maximized:{maximized}"));
        Assert.Equal(["location:2200,120", "maximized:True"], steps);

        // 2. First-run maximized window WITHOUT saved coordinates centers first, then maximizes.
        var firstRunMaximized = new WindowPreferenceDto(null, null, null, null, IsMaximized: true);
        Assert.Equal(new Size(1280, 800), Program.GetStartupWindowSize(firstRunMaximized));

        steps.Clear();
        Program.ApplyStartupWindowPlacement(
            firstRunMaximized,
            location => steps.Add($"location:{location.X},{location.Y}"),
            () => steps.Add("center"),
            maximized => steps.Add($"maximized:{maximized}"));
        Assert.Equal(["center", "maximized:True"], steps);

        // 3. Restored (unmaximized) window applies saved coordinates without maximizing.
        var restoredWindow = new WindowPreferenceDto(150, 90, 1100, 760, IsMaximized: false);
        Assert.Equal(new Size(1100, 760), Program.GetStartupWindowSize(restoredWindow));

        steps.Clear();
        Program.ApplyStartupWindowPlacement(
            restoredWindow,
            location => steps.Add($"location:{location.X},{location.Y}"),
            () => steps.Add("center"),
            maximized => steps.Add($"maximized:{maximized}"));
        Assert.Equal(["location:150,90"], steps);

        // 4. ApplicationLifetimeService.RequestClose marshals Close() through the UI-thread Invoke callback.
        using var loggerFactory = LoggerFactory.Create(_ => { });
        var lifetime = new ApplicationLifetimeService(loggerFactory.CreateLogger<ApplicationLifetimeService>());

        Assert.Throws<InvalidOperationException>(() => lifetime.RequestClose());

        var invokedOnUiThread = false;
        var closeCompleted = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        lifetime.AttachForTesting(
            uiInvoker: action =>
            {
                invokedOnUiThread = true;
                action();
            },
            closeAction: () => closeCompleted.TrySetResult(invokedOnUiThread));

        var closeResult = lifetime.RequestClose(closeDelay: TimeSpan.FromMilliseconds(10));
        Assert.True(closeResult.Closing);
        Assert.True(await closeCompleted.Task.WaitAsync(TimeSpan.FromSeconds(5)));
    }

    [Fact]
    public void CrossPlatformDataDirectoryAndRestoreFilters_ShareXdgAndMacOsPathsAndAllowAllFilenames()
    {
        var winDir = DatabasePathProvider.ResolveDataDirectory(
            DatabasePlatform.Windows,
            @"C:\Users\soere\AppData\Local",
            @"C:\Users\soere",
            xdgDataHome: null);
        Assert.Equal(Path.Combine(@"C:\Users\soere\AppData\Local", "Okf-Todo"), winDir);

        var macDir = DatabasePathProvider.ResolveDataDirectory(
            DatabasePlatform.MacOS,
            localApplicationDataPath: string.Empty,
            userProfilePath: "/Users/soere",
            xdgDataHome: null);
        Assert.Equal(Path.Combine("/Users/soere", "Library", "Application Support", "Okf-Todo"), macDir);

        var qualifiedXdgHome = Path.GetFullPath("custom-xdg-data");
        var linuxXdgDir = DatabasePathProvider.ResolveDataDirectory(
            DatabasePlatform.Linux,
            localApplicationDataPath: string.Empty,
            userProfilePath: Path.GetFullPath("linux-home"),
            xdgDataHome: qualifiedXdgHome);
        Assert.Equal(Path.Combine(qualifiedXdgHome, "Okf-Todo"), linuxXdgDir);

        var linuxDefaultDir = DatabasePathProvider.ResolveDataDirectory(
            DatabasePlatform.Linux,
            localApplicationDataPath: string.Empty,
            userProfilePath: "/home/soere",
            xdgDataHome: "relative/not-used");
        Assert.Equal(Path.Combine("/home/soere", ".local", "share", "Okf-Todo"), linuxDefaultDir);

        var defaultDataDirectory = DatabasePathProvider.GetDataDirectory();
        Assert.Equal(
            Path.Combine(defaultDataDirectory, "app-preferences.json"),
            new AppPreferencePathProvider().GetPreferencesPath());
        Assert.Equal(
            Path.Combine(linuxXdgDir, "integration", "mcp-config.json"),
            McpClientConfigurationService.ResolveFallbackConfigPath(linuxXdgDir));

        var restoreFilters = PhotinoFileSavePicker.GetNonWindowsRestoreFileFilters();
        Assert.Contains(restoreFilters, filter => filter.Extensions.Contains("db", StringComparer.Ordinal));
        Assert.Contains(restoreFilters, filter => filter.Extensions.Contains("*", StringComparer.Ordinal));
    }

    [Fact]
    public async Task SampleDataSeederImageRawStreamAndTrashLogging_UseIsSampleDataStreamRawBytesAndAppendLogsCleanly()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        using var loggerFactory = LoggerFactory.Create(_ => { });
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
        await using var db = new AppDbContext(options);
        await InitializeSchemaAsync(db, loggerFactory);

        var taskService = CreateTaskService(db, loggerFactory);
        var imageService = new ImageService(db, loggerFactory.CreateLogger<ImageService>());

        // 1. Personal task manually tagged "sample-data" (IsSampleData == false) must NOT be treated as seeded sample data.
        var personalTaggedTask = await taskService.CreateAsync(
            new TaskSaveRequest(
                null,
                "Personal task tagged sample-data by user",
                "REQUEST",
                null,
                "MARKDOWN",
                "NORMAL",
                null,
                null,
                null,
                null,
                Tags: ["sample-data"]),
            CancellationToken.None);

        var seeder = new SampleDataSeeder(
            db,
            taskService,
            new TaskChecklistService(db),
            new TaskAttachmentService(db),
            new TaskRelationService(db),
            imageService,
            loggerFactory.CreateLogger<SampleDataSeeder>());

        var seedResult = await seeder.SeedAsync(CancellationToken.None);
        Assert.Equal(50, seedResult.TaskCount);

        // Once real IsSampleData rows exist, a second SeedAsync call is rejected.
        await Assert.ThrowsAsync<InvalidOperationException>(() => seeder.SeedAsync(CancellationToken.None));

        // 2. ImageService.GetRawAsync returns exact binary bytes directly without Base64 conversion.
        byte[] rawPngBytes = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
        var createdImg = await imageService.CreateAsync(
            new ImageCreateRequest(
                null,
                personalTaggedTask.Id,
                "dot.png",
                "image/png",
                Convert.ToBase64String(rawPngBytes),
                1,
                1),
            CancellationToken.None);
        var rawLoaded = await imageService.GetRawAsync(createdImg.Id, CancellationToken.None);
        Assert.Equal("image/png", rawLoaded.MimeType);
        Assert.Equal(rawPngBytes, rawLoaded.ImageData);

        var missingImg = await Assert.ThrowsAsync<BridgeException>(() =>
            imageService.GetRawAsync(999_999, CancellationToken.None));
        Assert.Equal("NotFound", missingImg.Code);

        // 3. MoveToTrashAsync and RestoreFromTrashAsync append log entries without loading historical LogEntries collections.
        await taskService.MoveToTrashAsync(new TaskIdsRequest([personalTaggedTask.Id]), CancellationToken.None);
        await taskService.RestoreFromTrashAsync(new TaskIdsRequest([personalTaggedTask.Id]), CancellationToken.None);

        var timeline = await taskService.GetTimelineAsync(
            new TaskTimelineRequest(personalTaggedTask.Id),
            CancellationToken.None);
        Assert.Contains(timeline, item => item.Text == "Task moved to Trash");
        Assert.Contains(timeline, item => item.Text == "Task restored from Trash");
    }

    private static ServiceProvider BuildServices(SqliteConnection openConnection)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<AppDbContext>(options => options.UseSqlite(openConnection));
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<HtmlSanitizerService>();
        services.AddScoped<LookupSeedService>();
        services.AddScoped<TaskLifecycleService>();
        services.AddScoped<TaskListService>();
        services.AddScoped<TaskService>();
        services.AddScoped<TaskChecklistService>();
        services.AddScoped<TaskRelationService>();
        services.AddScoped<TaskAttachmentService>();
        services.AddSingleton<ApplicationCommandService>();
        return services.BuildServiceProvider();
    }

    private static async Task InitializeSchemaAsync(AppDbContext context, ILoggerFactory loggerFactory)
    {
        await context.Database.MigrateAsync();
        await new LookupSeedService(context, loggerFactory.CreateLogger<LookupSeedService>()).SeedAsync();
        await new TaskListService(context).EnsureDefaultListAsync();
    }

    private static TaskService CreateTaskService(AppDbContext context, ILoggerFactory loggerFactory)
    {
        var sanitizer = new HtmlSanitizerService();
        var lifecycle = new TaskLifecycleService(
            context,
            loggerFactory.CreateLogger<TaskLifecycleService>(),
            sanitizer);
        var listService = new TaskListService(context);
        return new TaskService(context, lifecycle, listService, sanitizer);
    }
}
