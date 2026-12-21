using Photino.Okf_Todo;

namespace Okf_Todo.Tests;

public sealed class ProgramDatabasePathTests
{
    [Fact]
    public void ResolveDatabasePath_AllowsAnIsolatedDesktopDatabase()
    {
        var testDirectory = Path.Combine(
            Path.GetTempPath(),
            "okf-todo-desktop-database-path-tests",
            Guid.NewGuid().ToString("N"));
        var databasePath = Path.Combine(testDirectory, "prototype.db");

        try
        {
            var result = Program.ResolveDatabasePath(
                ["--database-path", databasePath],
                isOkfCommandMode: false);

            Assert.Equal(Path.GetFullPath(databasePath), result);
            Assert.True(Directory.Exists(testDirectory));
        }
        finally
        {
            if (Directory.Exists(testDirectory))
            {
                Directory.Delete(testDirectory, recursive: true);
            }
        }
    }

    [Fact]
    public void ResolveDatabasePath_RejectsRelativeDesktopDatabasePath()
    {
        var exception = Assert.Throws<ArgumentException>(() => Program.ResolveDatabasePath(
            ["--database-path", "prototype.db"],
            isOkfCommandMode: false));

        Assert.Contains("absolute file path", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ResolveDatabasePath_PreservesTheOkfCommandOptionName()
    {
        var testDirectory = Path.Combine(
            Path.GetTempPath(),
            "okf-todo-okf-database-path-tests",
            Guid.NewGuid().ToString("N"));
        var databasePath = Path.Combine(testDirectory, "okf-command.db");

        try
        {
            var result = Program.ResolveDatabasePath(
                ["--okf-database-path", databasePath],
                isOkfCommandMode: true);

            Assert.Equal(Path.GetFullPath(databasePath), result);
        }
        finally
        {
            if (Directory.Exists(testDirectory))
            {
                Directory.Delete(testDirectory, recursive: true);
            }
        }
    }

    [Fact]
    public void ResolvePreferencesPath_AllowsIsolatedPreferencesFileAndDefaultsToNull()
    {
        Assert.Null(Program.ResolvePreferencesPath([]));

        var testDirectory = Path.Combine(
            Path.GetTempPath(),
            "okf-todo-preferences-path-tests",
            Guid.NewGuid().ToString("N"));
        var preferencesPath = Path.Combine(testDirectory, "isolated-preferences.json");

        try
        {
            var result = Program.ResolvePreferencesPath(["--preferences-path", preferencesPath]);

            Assert.Equal(Path.GetFullPath(preferencesPath), result);
            Assert.True(Directory.Exists(testDirectory));
        }
        finally
        {
            if (Directory.Exists(testDirectory))
            {
                Directory.Delete(testDirectory, recursive: true);
            }
        }
    }

    [Fact]
    public void ResolvePreferencesPath_RejectsRelativePreferencesPath()
    {
        var exception = Assert.Throws<ArgumentException>(() =>
            Program.ResolvePreferencesPath(["--preferences-path", "relative-preferences.json"]));

        Assert.Contains("absolute file path", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void GetSingleInstanceMutexName_KeepsGlobalNameForDefaultDatabaseAndHashesCustomDatabases()
    {
        var tempRoot = Path.Combine(Path.GetTempPath(), "okf-todo-mutex-tests");
        var defaultDb = Path.Combine(tempRoot, "Managed", "okf-todo.db");
        var sameDefaultNormalized = Path.Combine(tempRoot, "Managed", "sub", "..", "okf-todo.db");
        var customDbA = Path.Combine(tempRoot, "ProjectA", "tasks.db");
        var customDbB = Path.Combine(tempRoot, "ProjectB", "tasks.db");

        Assert.Equal(
            Program.DefaultSingleInstanceMutexName,
            Program.GetSingleInstanceMutexName(defaultDb, defaultDb, caseInsensitivePaths: true));
        Assert.Equal(
            Program.DefaultSingleInstanceMutexName,
            Program.GetSingleInstanceMutexName(
                sameDefaultNormalized.ToUpperInvariant(),
                defaultDb.ToLowerInvariant(),
                caseInsensitivePaths: true));

        var customMutexA1 = Program.GetSingleInstanceMutexName(customDbA, defaultDb, caseInsensitivePaths: true);
        var customMutexA2 = Program.GetSingleInstanceMutexName(
            customDbA.ToUpperInvariant(),
            defaultDb,
            caseInsensitivePaths: true);
        var customMutexB = Program.GetSingleInstanceMutexName(customDbB, defaultDb, caseInsensitivePaths: true);

        Assert.NotEqual(Program.DefaultSingleInstanceMutexName, customMutexA1);
        Assert.StartsWith($"{Program.DefaultSingleInstanceMutexName}_", customMutexA1, StringComparison.Ordinal);
        Assert.Equal(customMutexA1, customMutexA2);
        Assert.NotEqual(customMutexA1, customMutexB);

        // Case-sensitive platforms treat distinct casing as distinct paths.
        Assert.NotEqual(
            Program.GetSingleInstanceMutexName(customDbA.ToLowerInvariant(), defaultDb, caseInsensitivePaths: false),
            Program.GetSingleInstanceMutexName(customDbA.ToUpperInvariant(), defaultDb, caseInsensitivePaths: false));
    }
}
