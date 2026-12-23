using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace Okf_Todo.Tests;

internal static class DesktopBackupChecks
{
    // A daily snapshot taken after the last edit makes the close backup unnecessary.
    // In either case the recorded snapshot must contain the final task state.
    public static async Task AssertCurrentAsync(string databasePath, string preferencesPath,
        string backupDirectory, int expectedCount)
    {
        using var settings = JsonDocument.Parse(await File.ReadAllTextAsync(preferencesPath));
        var root = settings.RootElement;
        if (root.TryGetProperty("lastAutoBackupError", out var error))
            Assert.True(string.IsNullOrEmpty(error.GetString()), error.GetString());
        var name = root.GetProperty("lastAutoBackupFileName").GetString();
        Assert.NotNull(name);
        Assert.Matches(@"\Aokf-todo-(latest|daily-[0-9]{4}-[0-9]{2}-[0-9]{2})\.db\z", name);
        var snapshot = Path.Combine(backupDirectory, name);
        Assert.True(File.Exists(snapshot), $"Missing recorded backup {snapshot}");
        Assert.Null(new FileInfo(snapshot).LinkTarget);

        var final = await ReadTasksAsync(databasePath);
        Assert.Equal(expectedCount, final.Length);
        Assert.Equal(final, await ReadTasksAsync(snapshot));
    }

    private static async Task<string[]> ReadTasksAsync(string path)
    {
        await using var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = path, Mode = SqliteOpenMode.ReadOnly, Pooling = false
        }.ToString());
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT json_array(Id, Title, Body, TaskStatusId, CompletedAt, IsStarred, UpdatedAt)
            FROM TaskItems ORDER BY Id
            """;
        await using var reader = await command.ExecuteReaderAsync();
        var rows = new List<string>();
        while (await reader.ReadAsync()) rows.Add(reader.GetString(0));
        return rows.ToArray();
    }
}
