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
            if (Directory.Exists(preferencesDirectory))
            {
                Directory.Delete(preferencesDirectory, recursive: true);
            }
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
            if (Directory.Exists(preferencesDirectory))
            {
                Directory.Delete(preferencesDirectory, recursive: true);
            }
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
            Assert.Equal(UnsavedLifecycleActions.Save, loaded.UnsavedLifecycleAction);
        }
        finally
        {
            if (Directory.Exists(preferencesDirectory))
            {
                Directory.Delete(preferencesDirectory, recursive: true);
            }
        }
    }

    [Fact]
    public async Task LayoutPreference_PersistsUnsavedLifecycleActionAndValidatesValues()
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
            Assert.Equal(UnsavedLifecycleActions.Save, initial.UnsavedLifecycleAction);

            var savedAsk = await service.SaveLayoutPreferenceAsync(
                new LayoutPreferenceSaveRequest(
                    null,
                    null,
                    null,
                    UnsavedLifecycleAction: "ask"),
                CancellationToken.None);
            Assert.Equal(UnsavedLifecycleActions.Ask, savedAsk.UnsavedLifecycleAction);

            // Saving another layout field without specifying UnsavedLifecycleAction preserves ASK.
            var preserved = await service.SaveLayoutPreferenceAsync(
                new LayoutPreferenceSaveRequest(420, null, null),
                CancellationToken.None);
            Assert.Equal(UnsavedLifecycleActions.Ask, preserved.UnsavedLifecycleAction);

            var reloaded = await service.GetLayoutPreferenceAsync(CancellationToken.None);
            Assert.Equal(UnsavedLifecycleActions.Ask, reloaded.UnsavedLifecycleAction);

            var exception = await Assert.ThrowsAsync<ValidationException>(() =>
                service.SaveLayoutPreferenceAsync(
                    new LayoutPreferenceSaveRequest(
                        null,
                        null,
                        null,
                        UnsavedLifecycleAction: "DISCARD"),
                    CancellationToken.None));
            Assert.Equal("unsavedLifecycleAction", exception.Field);
        }
        finally
        {
            if (Directory.Exists(preferencesDirectory))
            {
                Directory.Delete(preferencesDirectory, recursive: true);
            }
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
            if (Directory.Exists(preferencesDirectory))
            {
                Directory.Delete(preferencesDirectory, recursive: true);
            }
        }
    }

    [Fact]
    public async Task ConcurrentPreferenceSaves_PreserveAllIndependentSettingsWithoutCorruptingFile()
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

            async Task RunWithScopedServiceAsync(Func<AppPreferenceService, Task> action)
            {
                await using var scopedContext = new AppDbContext(options);
                var scopedService = new AppPreferenceService(
                    scopedContext,
                    pathProvider,
                    NullLogger<AppPreferenceService>.Instance);
                await action(scopedService);
            }

            await Task.WhenAll(
                Task.Run(() => RunWithScopedServiceAsync(service => service.SaveEditorPreferenceAsync(
                    new EditorPreferenceSaveRequest("MARKDOWN", MarkdownEditTypes.Wysiwyg, 480),
                    CancellationToken.None))),
                Task.Run(() => RunWithScopedServiceAsync(service => service.SaveLayoutPreferenceAsync(
                    new LayoutPreferenceSaveRequest(
                        420,
                        300,
                        LayoutPreferenceModes.SideBySide,
                        ShowSourceFields: true,
                        ShowOwner: true,
                        ColorScheme: ColorSchemes.Dark,
                        FontSize: FontSizeModes.Large,
                        UnsavedLifecycleAction: UnsavedLifecycleActions.Ask),
                    CancellationToken.None))),
                Task.Run(() => RunWithScopedServiceAsync(service => service.SaveWindowPreferenceAsync(
                    new WindowPreferenceSaveRequest(140, 90, 1440, 900, IsMaximized: false),
                    CancellationToken.None))),
                Task.Run(() => RunWithScopedServiceAsync(service => service.SaveTaskExportColumnPreferenceAsync(
                    new TaskExportColumnPreferenceSaveRequest(["ID", "TITLE", "STATUS"]),
                    CancellationToken.None))),
                Task.Run(() => RunWithScopedServiceAsync(async service =>
                {
                    for (var i = 0; i < 5; i++)
                    {
                        _ = await service.GetLayoutPreferenceAsync(CancellationToken.None);
                        _ = await service.GetEditorPreferenceAsync(CancellationToken.None);
                    }
                })));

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
            Assert.Equal(UnsavedLifecycleActions.Ask, layout.UnsavedLifecycleAction);
            Assert.True(layout.ShowSourceFields);
            Assert.True(layout.ShowOwner);
            Assert.Equal(1440, window.Width);
            Assert.Equal(900, window.Height);
            Assert.Equal(["ID", "TITLE", "STATUS"], export.Columns);
        }
        finally
        {
            if (Directory.Exists(preferencesDirectory))
            {
                Directory.Delete(preferencesDirectory, recursive: true);
            }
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
