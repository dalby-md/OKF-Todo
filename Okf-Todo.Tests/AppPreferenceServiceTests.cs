using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Photino.Okf_Todo.Data;
using Photino.Okf_Todo.Services;

namespace Okf_Todo.Tests;

public sealed class AppPreferenceServiceTests
{
    [Fact]
    public async Task EditorPreference_AllowsTwoHundredPixelMinimum()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        var preferencesDirectory = Path.Combine(
            Path.GetTempPath(),
            "Okf-Todo.Tests",
            Guid.NewGuid().ToString("N"));
        var preferencesPath = Path.Combine(preferencesDirectory, "app-preferences.json");

        try
        {
            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseSqlite(connection)
                .Options;

            await using var dbContext = new AppDbContext(options);
            await dbContext.Database.EnsureCreatedAsync();

            var now = DateTime.UtcNow;
            dbContext.BodyFormats.Add(new BodyFormat
            {
                Code = "HTML",
                Name = "HTML",
                SortOrder = 10,
                IsActive = true,
                IsSystem = true,
                IsSelected = true,
                CreatedAt = now,
                UpdatedAt = now
            });
            await dbContext.SaveChangesAsync();

            var service = new AppPreferenceService(
                dbContext,
                new TestAppPreferencePathProvider(preferencesPath),
                NullLogger<AppPreferenceService>.Instance);

            var saved = await service.SaveEditorPreferenceAsync(
                new EditorPreferenceSaveRequest("HTML", MarkdownEditTypes.Markdown, 200),
                CancellationToken.None);

            Assert.Equal(200, saved.EditorHeight);

            var exception = await Assert.ThrowsAsync<ValidationException>(() =>
                service.SaveEditorPreferenceAsync(
                    new EditorPreferenceSaveRequest("HTML", MarkdownEditTypes.Markdown, 199),
                    CancellationToken.None));

            Assert.Equal("editorHeight", exception.Field);
        }
        finally
        {
            OkfTodo.TestSupport.TestDirectory.Delete(preferencesDirectory);
        }
    }

    [Fact]
    public async Task WindowPreference_PreservesRestoredBoundsWhenSavedAsMaximized()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        var preferencesDirectory = Path.Combine(
            Path.GetTempPath(),
            "Okf-Todo.Tests",
            Guid.NewGuid().ToString("N"));
        var preferencesPath = Path.Combine(preferencesDirectory, "app-preferences.json");

        try
        {
            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseSqlite(connection)
                .Options;

            await using var dbContext = new AppDbContext(options);
            var service = new AppPreferenceService(
                dbContext,
                new TestAppPreferencePathProvider(preferencesPath),
                NullLogger<AppPreferenceService>.Instance);

            var initial = await service.GetWindowPreferenceAsync(CancellationToken.None);
            Assert.True(initial.IsMaximized);
            Assert.Null(initial.Left);
            Assert.Null(initial.Top);
            Assert.Null(initial.Width);
            Assert.Null(initial.Height);

            var restored = await service.SaveWindowPreferenceAsync(
                new WindowPreferenceSaveRequest(120, 80, 1440, 900, false),
                CancellationToken.None);

            Assert.False(restored.IsMaximized);
            Assert.Equal(120, restored.Left);
            Assert.Equal(80, restored.Top);
            Assert.Equal(1440, restored.Width);
            Assert.Equal(900, restored.Height);

            var maximized = await service.SaveWindowPreferenceAsync(
                new WindowPreferenceSaveRequest(null, null, null, null, true),
                CancellationToken.None);

            Assert.True(maximized.IsMaximized);
            Assert.Equal(120, maximized.Left);
            Assert.Equal(80, maximized.Top);
            Assert.Equal(1440, maximized.Width);
            Assert.Equal(900, maximized.Height);

            var loaded = await service.GetWindowPreferenceAsync(CancellationToken.None);
            Assert.True(loaded.IsMaximized);
            Assert.Equal(120, loaded.Left);
            Assert.Equal(80, loaded.Top);
            Assert.Equal(1440, loaded.Width);
            Assert.Equal(900, loaded.Height);
        }
        finally
        {
            OkfTodo.TestSupport.TestDirectory.Delete(preferencesDirectory);
        }
    }

    [Fact]
    public async Task LayoutPreference_PersistsReadyViewSort()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        var preferencesDirectory = Path.Combine(
            Path.GetTempPath(),
            "Okf-Todo.Tests",
            Guid.NewGuid().ToString("N"));
        var preferencesPath = Path.Combine(preferencesDirectory, "app-preferences.json");

        try
        {
            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseSqlite(connection)
                .Options;

            await using var dbContext = new AppDbContext(options);
            var service = new AppPreferenceService(
                dbContext,
                new TestAppPreferencePathProvider(preferencesPath),
                NullLogger<AppPreferenceService>.Instance);

            var saved = await service.SaveLayoutPreferenceAsync(
                new LayoutPreferenceSaveRequest(
                    null,
                    null,
                    null,
                    TaskSortModes: new Dictionary<string, string>
                    {
                        ["ready"] = TaskListSortModes.DueDate
                    },
                    TaskSortDirections: new Dictionary<string, string>
                    {
                        ["ready"] = TaskListSortDirections.Descending
                    }),
                CancellationToken.None);

            Assert.Equal(TaskListSortModes.DueDate, saved.TaskSortModes["ready"]);
            Assert.Equal(TaskListSortDirections.Descending, saved.TaskSortDirections["ready"]);

            var loaded = await service.GetLayoutPreferenceAsync(CancellationToken.None);
            Assert.Equal(TaskListSortModes.DueDate, loaded.TaskSortModes["ready"]);
            Assert.Equal(TaskListSortDirections.Descending, loaded.TaskSortDirections["ready"]);
            Assert.Equal(UnsavedChangesActions.Ask, loaded.UnsavedChangesAction);
            Assert.Equal(14, loaded.UpcomingDeadlineDays);
            Assert.Equal(FinishedTaskNavigationModes.StayWithUndo, loaded.FinishedTaskNavigation);
        }
        finally
        {
            OkfTodo.TestSupport.TestDirectory.Delete(preferencesDirectory);
        }
    }

    [Fact]
    public async Task LayoutPreference_PersistsUnsavedChangesActionAndValidatesValues()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        var preferencesDirectory = Path.Combine(
            Path.GetTempPath(),
            "Okf-Todo.Tests",
            Guid.NewGuid().ToString("N"));
        var preferencesPath = Path.Combine(preferencesDirectory, "app-preferences.json");

        try
        {
            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseSqlite(connection)
                .Options;

            await using var dbContext = new AppDbContext(options);
            var service = new AppPreferenceService(
                dbContext,
                new TestAppPreferencePathProvider(preferencesPath),
                NullLogger<AppPreferenceService>.Instance);

            var initial = await service.GetLayoutPreferenceAsync(CancellationToken.None);
            Assert.Equal(UnsavedChangesActions.Ask, initial.UnsavedChangesAction);

            var savedAuto = await service.SaveLayoutPreferenceAsync(
                new LayoutPreferenceSaveRequest(
                    null,
                    null,
                    null,
                    UnsavedChangesAction: "save"),
                CancellationToken.None);
            Assert.Equal(UnsavedChangesActions.Save, savedAuto.UnsavedChangesAction);

            // Saving another layout field without specifying UnsavedChangesAction preserves SAVE.
            var preserved = await service.SaveLayoutPreferenceAsync(
                new LayoutPreferenceSaveRequest(420, null, null),
                CancellationToken.None);
            Assert.Equal(UnsavedChangesActions.Save, preserved.UnsavedChangesAction);

            var reloaded = await service.GetLayoutPreferenceAsync(CancellationToken.None);
            Assert.Equal(UnsavedChangesActions.Save, reloaded.UnsavedChangesAction);

            var exception = await Assert.ThrowsAsync<ValidationException>(() =>
                service.SaveLayoutPreferenceAsync(
                    new LayoutPreferenceSaveRequest(
                        null,
                        null,
                        null,
                        UnsavedChangesAction: "DISCARD"),
                    CancellationToken.None));
            Assert.Equal("unsavedChangesAction", exception.Field);
        }
        finally
        {
            OkfTodo.TestSupport.TestDirectory.Delete(preferencesDirectory);
        }
    }

    [Fact]
    public async Task LayoutPreference_PersistsFinishedTaskNavigationAndValidatesValues()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        var preferencesDirectory = Path.Combine(
            Path.GetTempPath(),
            "Okf-Todo.Tests",
            Guid.NewGuid().ToString("N"));
        var preferencesPath = Path.Combine(preferencesDirectory, "app-preferences.json");

        try
        {
            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseSqlite(connection)
                .Options;

            await using var dbContext = new AppDbContext(options);
            var service = new AppPreferenceService(
                dbContext,
                new TestAppPreferencePathProvider(preferencesPath),
                NullLogger<AppPreferenceService>.Instance);

            var initial = await service.GetLayoutPreferenceAsync(CancellationToken.None);
            Assert.Equal(FinishedTaskNavigationModes.StayWithUndo, initial.FinishedTaskNavigation);

            var savedSwitch = await service.SaveLayoutPreferenceAsync(
                new LayoutPreferenceSaveRequest(
                    null,
                    null,
                    null,
                    FinishedTaskNavigation: "switch_to_view"),
                CancellationToken.None);
            Assert.Equal(FinishedTaskNavigationModes.SwitchToView, savedSwitch.FinishedTaskNavigation);

            // Saving another layout field without specifying FinishedTaskNavigation preserves SWITCH_TO_VIEW.
            var preserved = await service.SaveLayoutPreferenceAsync(
                new LayoutPreferenceSaveRequest(420, null, null),
                CancellationToken.None);
            Assert.Equal(FinishedTaskNavigationModes.SwitchToView, preserved.FinishedTaskNavigation);

            var reloadedSwitch = await service.GetLayoutPreferenceAsync(CancellationToken.None);
            Assert.Equal(FinishedTaskNavigationModes.SwitchToView, reloadedSwitch.FinishedTaskNavigation);

            var savedStay = await service.SaveLayoutPreferenceAsync(
                new LayoutPreferenceSaveRequest(
                    null,
                    null,
                    null,
                    FinishedTaskNavigation: "stay_with_undo"),
                CancellationToken.None);
            Assert.Equal(FinishedTaskNavigationModes.StayWithUndo, savedStay.FinishedTaskNavigation);

            var exception = await Assert.ThrowsAsync<ValidationException>(() =>
                service.SaveLayoutPreferenceAsync(
                    new LayoutPreferenceSaveRequest(
                        null,
                        null,
                        null,
                        FinishedTaskNavigation: "CLOSE"),
                    CancellationToken.None));
            Assert.Equal("finishedTaskNavigation", exception.Field);

            // Unknown or missing stored JSON value falls back safely to STAY_WITH_UNDO on read.
            await File.WriteAllTextAsync(
                preferencesPath,
                """{"finishedTaskNavigation": "INVALID_VALUE"}""");
            var fallback = await service.GetLayoutPreferenceAsync(CancellationToken.None);
            Assert.Equal(FinishedTaskNavigationModes.StayWithUndo, fallback.FinishedTaskNavigation);
        }
        finally
        {
            OkfTodo.TestSupport.TestDirectory.Delete(preferencesDirectory);
        }
    }

    [Fact]
    public async Task LayoutPreference_PersistsUpcomingDeadlineDaysAndValidatesRange()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        var preferencesDirectory = Path.Combine(
            Path.GetTempPath(),
            "Okf-Todo.Tests",
            Guid.NewGuid().ToString("N"));
        var preferencesPath = Path.Combine(preferencesDirectory, "app-preferences.json");

        try
        {
            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseSqlite(connection)
                .Options;

            await using var dbContext = new AppDbContext(options);
            var service = new AppPreferenceService(
                dbContext,
                new TestAppPreferencePathProvider(preferencesPath),
                NullLogger<AppPreferenceService>.Instance);

            var initial = await service.GetLayoutPreferenceAsync(CancellationToken.None);
            Assert.Equal(14, initial.UpcomingDeadlineDays);

            var savedThirty = await service.SaveLayoutPreferenceAsync(
                new LayoutPreferenceSaveRequest(
                    null,
                    null,
                    null,
                    UpcomingDeadlineDays: 30),
                CancellationToken.None);
            Assert.Equal(30, savedThirty.UpcomingDeadlineDays);

            // Partial save preserves existing UpcomingDeadlineDays.
            var preservedThirty = await service.SaveLayoutPreferenceAsync(
                new LayoutPreferenceSaveRequest(420, null, null),
                CancellationToken.None);
            Assert.Equal(30, preservedThirty.UpcomingDeadlineDays);

            var reloadedThirty = await service.GetLayoutPreferenceAsync(CancellationToken.None);
            Assert.Equal(30, reloadedThirty.UpcomingDeadlineDays);

            // Zero is a valid setting (disable upcoming highlight) and must not fall back to 14.
            var savedZero = await service.SaveLayoutPreferenceAsync(
                new LayoutPreferenceSaveRequest(
                    null,
                    null,
                    null,
                    UpcomingDeadlineDays: 0),
                CancellationToken.None);
            Assert.Equal(0, savedZero.UpcomingDeadlineDays);

            var preservedZero = await service.SaveLayoutPreferenceAsync(
                new LayoutPreferenceSaveRequest(430, null, null),
                CancellationToken.None);
            Assert.Equal(0, preservedZero.UpcomingDeadlineDays);

            var reloadedZero = await service.GetLayoutPreferenceAsync(CancellationToken.None);
            Assert.Equal(0, reloadedZero.UpcomingDeadlineDays);

            var savedMax = await service.SaveLayoutPreferenceAsync(
                new LayoutPreferenceSaveRequest(
                    null,
                    null,
                    null,
                    UpcomingDeadlineDays: 365),
                CancellationToken.None);
            Assert.Equal(365, savedMax.UpcomingDeadlineDays);

            var negativeEx = await Assert.ThrowsAsync<ValidationException>(() =>
                service.SaveLayoutPreferenceAsync(
                    new LayoutPreferenceSaveRequest(
                        null,
                        null,
                        null,
                        UpcomingDeadlineDays: -1),
                    CancellationToken.None));
            Assert.Equal("upcomingDeadlineDays", negativeEx.Field);

            var tooHighEx = await Assert.ThrowsAsync<ValidationException>(() =>
                service.SaveLayoutPreferenceAsync(
                    new LayoutPreferenceSaveRequest(
                        null,
                        null,
                        null,
                        UpcomingDeadlineDays: 366),
                    CancellationToken.None));
            Assert.Equal("upcomingDeadlineDays", tooHighEx.Field);

            // Out-of-range stored JSON value falls back safely to default 14 on read.
            await File.WriteAllTextAsync(
                preferencesPath,
                """{"upcomingDeadlineDays": 999}""");
            var fallback = await service.GetLayoutPreferenceAsync(CancellationToken.None);
            Assert.Equal(14, fallback.UpcomingDeadlineDays);
        }
        finally
        {
            OkfTodo.TestSupport.TestDirectory.Delete(preferencesDirectory);
        }
    }

    [Fact]
    public async Task TaskExportColumnPreference_PersistsSelectedColumnsForCurrentUser()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        var preferencesDirectory = Path.Combine(
            Path.GetTempPath(),
            "Okf-Todo.Tests",
            Guid.NewGuid().ToString("N"));
        var preferencesPath = Path.Combine(preferencesDirectory, "app-preferences.json");

        try
        {
            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseSqlite(connection)
                .Options;

            await using var dbContext = new AppDbContext(options);
            var service = new AppPreferenceService(
                dbContext,
                new TestAppPreferencePathProvider(preferencesPath),
                NullLogger<AppPreferenceService>.Instance);

            var defaults = await service.GetTaskExportColumnPreferenceAsync(CancellationToken.None);
            Assert.Equal(TaskMarkdownExportColumns.Default, defaults.Columns);
            Assert.DoesNotContain(TaskMarkdownExportColumns.ChecklistItems, defaults.Columns);
            Assert.Equal(TaskMarkdownExportSortModes.CurrentTaskOrder, defaults.SortMode);
            Assert.Equal(
                TaskMarkdownExportSortDirections.Descending,
                defaults.SortDirections[TaskMarkdownExportColumns.Updated]);

            var saved = await service.SaveTaskExportColumnPreferenceAsync(
                new TaskExportColumnPreferenceSaveRequest(
                    [TaskMarkdownExportColumns.Tags, TaskMarkdownExportColumns.Title],
                    TaskMarkdownExportSortModes.Recipe,
                    new Dictionary<string, string>
                    {
                        [TaskMarkdownExportColumns.Tags] = TaskMarkdownExportSortDirections.Descending,
                        [TaskMarkdownExportColumns.Title] = TaskMarkdownExportSortDirections.Ascending
                    }),
                CancellationToken.None);
            Assert.Equal(
                [TaskMarkdownExportColumns.Tags, TaskMarkdownExportColumns.Title],
                saved.Columns);
            Assert.Equal(TaskMarkdownExportSortModes.Recipe, saved.SortMode);
            Assert.Equal(
                TaskMarkdownExportSortDirections.Descending,
                saved.SortDirections[TaskMarkdownExportColumns.Tags]);

            var loaded = await service.GetTaskExportColumnPreferenceAsync(CancellationToken.None);
            Assert.Equal(saved.Columns, loaded.Columns);
            Assert.Equal(saved.SortMode, loaded.SortMode);
            Assert.Equal(saved.SortDirections, loaded.SortDirections);

            var exception = await Assert.ThrowsAsync<ValidationException>(() =>
                service.SaveTaskExportColumnPreferenceAsync(
                    new TaskExportColumnPreferenceSaveRequest([]),
                    CancellationToken.None));
            Assert.Equal("columns", exception.Field);
        }
        finally
        {
            OkfTodo.TestSupport.TestDirectory.Delete(preferencesDirectory);
        }
    }

    [Fact]
    public async Task ConcurrentPreferenceSaves_PreserveAllIndependentSettingsWithoutCorruptingFile()
    {
        var preferencesDirectory = Path.Combine(
            Path.GetTempPath(),
            "Okf-Todo.Tests",
            Guid.NewGuid().ToString("N"));
        var preferencesPath = Path.Combine(preferencesDirectory, "app-preferences.json");

        try
        {
            Directory.CreateDirectory(preferencesDirectory);
            var connectionString = new SqliteConnectionStringBuilder
            {
                DataSource = Path.Combine(preferencesDirectory, "preferences-test.db"),
                Pooling = false
            }.ToString();
            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseSqlite(connectionString)
                .Options;

            await using (var setupContext = new AppDbContext(options))
            {
                await setupContext.Database.EnsureCreatedAsync();
                var now = DateTime.UtcNow;
                setupContext.BodyFormats.AddRange(
                    new BodyFormat
                    {
                        Code = "HTML",
                        Name = "HTML",
                        SortOrder = 10,
                        IsActive = true,
                        IsSystem = true,
                        IsSelected = true,
                        CreatedAt = now,
                        UpdatedAt = now
                    },
                    new BodyFormat
                    {
                        Code = "MARKDOWN",
                        Name = "Markdown",
                        SortOrder = 20,
                        IsActive = true,
                        IsSystem = true,
                        IsSelected = false,
                        CreatedAt = now,
                        UpdatedAt = now
                    });
                await setupContext.SaveChangesAsync();
            }

            var pathProvider = new TestAppPreferencePathProvider(preferencesPath);

            var gate = new EditorConnectionGate();
            var concurrentOptions = new DbContextOptionsBuilder<AppDbContext>(options)
                .AddInterceptors(gate).Options;
            var connections = new HashSet<DbConnection>();

            async Task RunWithScopedServiceAsync(Func<AppPreferenceService, Task> action)
            {
                await using var scopedContext = new AppDbContext(concurrentOptions);
                connections.Add(scopedContext.Database.GetDbConnection());
                var scopedService = new AppPreferenceService(
                    scopedContext,
                    pathProvider,
                    NullLogger<AppPreferenceService>.Instance);
                await action(scopedService);
            }

            // The editor validates the format while holding the preference file lock.
            // Pause that query until the other writers and the reader have all queued.
            var editorSave = RunWithScopedServiceAsync(service => service.SaveEditorPreferenceAsync(
                new EditorPreferenceSaveRequest("MARKDOWN", MarkdownEditTypes.Wysiwyg, 480),
                CancellationToken.None));
            var pending = new List<Task> { editorSave };
            try
            {
                var first = await Task.WhenAny(gate.Entered.Task, editorSave).WaitAsync(TimeSpan.FromSeconds(15));
                await first;
                Assert.Same(gate.Entered.Task, first);
                pending.Add(RunWithScopedServiceAsync(service => service.SaveLayoutPreferenceAsync(
                    new LayoutPreferenceSaveRequest(
                        420,
                        300,
                        LayoutPreferenceModes.SideBySide,
                        ShowSourceFields: true,
                        ShowOwner: true,
                        ColorScheme: ColorSchemes.Dark,
                        FontSize: FontSizeModes.Large,
                        UnsavedChangesAction: UnsavedChangesActions.Save,
                        UpcomingDeadlineDays: 21,
                        FinishedTaskNavigation: FinishedTaskNavigationModes.SwitchToView),
                    CancellationToken.None)));
                pending.Add(RunWithScopedServiceAsync(service => service.SaveWindowPreferenceAsync(
                    new WindowPreferenceSaveRequest(140, 90, 1440, 900, IsMaximized: false),
                    CancellationToken.None)));
                pending.Add(RunWithScopedServiceAsync(service => service.SaveTaskExportColumnPreferenceAsync(
                    new TaskExportColumnPreferenceSaveRequest(["ID", "TITLE", "STATUS"]),
                    CancellationToken.None)));
                pending.Add(RunWithScopedServiceAsync(async service =>
                {
                    for (var i = 0; i < 5; i++)
                    {
                        _ = await service.GetLayoutPreferenceAsync(CancellationToken.None);
                        _ = await service.GetEditorPreferenceAsync(CancellationToken.None);
                    }
                }));
                Assert.Equal(5, connections.Count);
                Assert.All(pending, operation => Assert.False(operation.IsCompleted));
            }
            finally
            {
                gate.Resume.TrySetResult();
                await Task.WhenAll(pending).WaitAsync(TimeSpan.FromSeconds(30));
            }

            await using var verifyContext = new AppDbContext(options);
            var verifyService = new AppPreferenceService(
                verifyContext,
                pathProvider,
                NullLogger<AppPreferenceService>.Instance);

            var editor = await verifyService.GetEditorPreferenceAsync(CancellationToken.None);
            var layout = await verifyService.GetLayoutPreferenceAsync(CancellationToken.None);
            var window = await verifyService.GetWindowPreferenceAsync(CancellationToken.None);
            var export = await verifyService.GetTaskExportColumnPreferenceAsync(CancellationToken.None);

            Assert.Equal("MARKDOWN", editor.BodyFormatCode);
            Assert.Equal(480, editor.EditorHeight);
            Assert.Equal(ColorSchemes.Dark, layout.ColorScheme);
            Assert.Equal(FontSizeModes.Large, layout.FontSize);
            Assert.Equal(UnsavedChangesActions.Save, layout.UnsavedChangesAction);
            Assert.Equal(21, layout.UpcomingDeadlineDays);
            Assert.Equal(FinishedTaskNavigationModes.SwitchToView, layout.FinishedTaskNavigation);
            Assert.True(layout.ShowSourceFields);
            Assert.True(layout.ShowOwner);
            Assert.Equal(1440, window.Width);
            Assert.Equal(900, window.Height);
            Assert.Equal(["ID", "TITLE", "STATUS"], export.Columns);
        }
        finally
        {
            OkfTodo.TestSupport.TestDirectory.Delete(preferencesDirectory);
        }
    }

    private sealed class EditorConnectionGate : DbConnectionInterceptor
    {
        public TaskCompletionSource Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Resume { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public override async ValueTask<InterceptionResult> ConnectionOpeningAsync(
            DbConnection connection, ConnectionEventData eventData, InterceptionResult result,
            CancellationToken cancellationToken = default)
        {
            Entered.TrySetResult();
            await Resume.Task.WaitAsync(TimeSpan.FromSeconds(30), cancellationToken);
            return result;
        }
    }

    private sealed class TestAppPreferencePathProvider(string preferencesPath) : IAppPreferencePathProvider
    {
        public string GetPreferencesPath()
        {
            return preferencesPath;
        }
    }
}
