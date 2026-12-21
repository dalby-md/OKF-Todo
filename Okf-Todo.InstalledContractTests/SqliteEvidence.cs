using Microsoft.Data.Sqlite;

namespace OkfTodo.InstalledContractTests;

internal static class SqliteEvidence
{
    public static async Task<TaskRow> ReadTaskAsync(string databasePath, int taskId)
    {
        await using var connection = await OpenReadOnlyAsync(databasePath);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT Title, Body, UpdatedAt FROM TaskItems WHERE Id = $taskId;";
        command.Parameters.AddWithValue("$taskId", taskId);
        await using var reader = await command.ExecuteReaderAsync();
        if (!await reader.ReadAsync())
        {
            throw new InvalidDataException($"Task {taskId} was not found in isolated SQLite database.");
        }

        return new TaskRow(
            reader.GetString(0),
            reader.IsDBNull(1) ? null : reader.GetString(1),
            reader.GetString(2));
    }

    public static async Task<long> CountLogEntriesAsync(string databasePath, int taskId, string logTypeCode)
    {
        await using var connection = await OpenReadOnlyAsync(databasePath);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT COUNT(*)
            FROM TaskLogEntries AS log
            INNER JOIN TaskLogTypes AS type ON type.Id = log.TaskLogTypeId
            WHERE log.TaskId = $taskId AND type.Code = $logTypeCode;
            """;
        command.Parameters.AddWithValue("$taskId", taskId);
        command.Parameters.AddWithValue("$logTypeCode", logTypeCode);
        return Convert.ToInt64(await command.ExecuteScalarAsync());
    }

    public static async Task<AttachmentRow> ReadAttachmentAsync(string databasePath, int taskId, string fileName)
    {
        await using var connection = await OpenReadOnlyAsync(databasePath);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT FileName, ContentType, FileSize, Sha256Hash, ContentBlob, Description
            FROM TaskAttachments
            WHERE TaskId = $taskId AND FileName = $fileName;
            """;
        command.Parameters.AddWithValue("$taskId", taskId);
        command.Parameters.AddWithValue("$fileName", fileName);
        await using var reader = await command.ExecuteReaderAsync();
        if (!await reader.ReadAsync())
        {
            throw new InvalidDataException($"Attachment '{fileName}' was not found for task {taskId}.");
        }

        return new AttachmentRow(
            reader.GetString(0),
            reader.IsDBNull(1) ? null : reader.GetString(1),
            reader.GetInt64(2),
            reader.IsDBNull(3) ? null : reader.GetString(3),
            (byte[])reader[4],
            reader.IsDBNull(5) ? null : reader.GetString(5));
    }

    public static async Task<IReadOnlyDictionary<string, OkfDocumentedTable>> InspectLiveSchemaAsync(string databasePath)
    {
        await using var connection = await OpenReadOnlyAsync(databasePath);
        var tableNames = new List<string>();
        await using (var tablesCommand = connection.CreateCommand())
        {
            tablesCommand.CommandText = """
                SELECT name
                FROM sqlite_master
                WHERE type = 'table'
                  AND name NOT LIKE 'sqlite_%'
                  AND name NOT LIKE '__EFMigrations%'
                ORDER BY name;
                """;
            await using var reader = await tablesCommand.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                tableNames.Add(reader.GetString(0));
            }
        }

        var schemas = new Dictionary<string, OkfDocumentedTable>(StringComparer.Ordinal);
        foreach (var tableName in tableNames)
        {
            var escapedTable = tableName.Replace("\"", "\"\"", StringComparison.Ordinal);

            var columns = new List<OkfColumnSpec>();
            await using (var columnsCommand = connection.CreateCommand())
            {
                columnsCommand.CommandText = $"PRAGMA table_xinfo(\"{escapedTable}\");";
                await using var reader = await columnsCommand.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    var hidden = reader.GetInt32(reader.GetOrdinal("hidden"));
                    if (hidden != 0)
                    {
                        continue;
                    }

                    var name = reader.GetString(reader.GetOrdinal("name"));
                    var sqliteType = reader.GetString(reader.GetOrdinal("type"));
                    var notNullFlag = reader.GetInt32(reader.GetOrdinal("notnull"));
                    var pkPosition = reader.GetInt32(reader.GetOrdinal("pk"));
                    columns.Add(new OkfColumnSpec(
                        name,
                        string.IsNullOrWhiteSpace(sqliteType) ? "ANY" : sqliteType,
                        notNullFlag != 0 || pkPosition > 0,
                        pkPosition));
                }
            }

            var foreignKeys = new List<OkfForeignKeySpec>();
            await using (var fkCommand = connection.CreateCommand())
            {
                fkCommand.CommandText = $"PRAGMA foreign_key_list(\"{escapedTable}\");";
                await using var reader = await fkCommand.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    foreignKeys.Add(new OkfForeignKeySpec(
                        reader.GetString(reader.GetOrdinal("from")),
                        reader.GetString(reader.GetOrdinal("table")),
                        reader.GetString(reader.GetOrdinal("to")),
                        reader.GetString(reader.GetOrdinal("on_delete")),
                        reader.GetString(reader.GetOrdinal("on_update"))));
                }
            }

            var indexHeaders = new List<(string Name, bool IsUnique, bool IsPartial)>();
            await using (var indexListCommand = connection.CreateCommand())
            {
                indexListCommand.CommandText = $"PRAGMA index_list(\"{escapedTable}\");";
                await using var reader = await indexListCommand.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    indexHeaders.Add((
                        reader.GetString(reader.GetOrdinal("name")),
                        reader.GetInt32(reader.GetOrdinal("unique")) != 0,
                        reader.GetInt32(reader.GetOrdinal("partial")) != 0));
                }
            }

            var indexes = new List<OkfIndexSpec>();
            foreach (var header in indexHeaders.OrderBy(item => item.Name, StringComparer.Ordinal))
            {
                var escapedIndex = header.Name.Replace("\"", "\"\"", StringComparison.Ordinal);
                var indexColumns = new List<(int SeqNo, string Name)>();
                await using var indexInfoCommand = connection.CreateCommand();
                indexInfoCommand.CommandText = $"PRAGMA index_info(\"{escapedIndex}\");";
                await using var reader = await indexInfoCommand.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    var seqNo = reader.GetInt32(reader.GetOrdinal("seqno"));
                    var colName = reader.GetString(reader.GetOrdinal("name"));
                    indexColumns.Add((seqNo, colName));
                }

                indexes.Add(new OkfIndexSpec(
                    header.Name,
                    indexColumns.OrderBy(item => item.SeqNo).Select(item => item.Name).ToArray(),
                    header.IsUnique,
                    header.IsPartial));
            }

            schemas.Add(
                tableName,
                new OkfDocumentedTable(
                    tableName,
                    columns,
                    foreignKeys.OrderBy(item => item.FromColumn, StringComparer.Ordinal).ToArray(),
                    indexes));
        }

        return schemas;
    }

    private static async Task<SqliteConnection> OpenReadOnlyAsync(string databasePath)
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = databasePath,
            Mode = SqliteOpenMode.ReadOnly,
            Pooling = false
        }.ToString());
        await connection.OpenAsync();
        return connection;
    }
}

internal sealed record TaskRow(string Title, string? Body, string UpdatedAt);

internal sealed record AttachmentRow(
    string FileName,
    string? ContentType,
    long FileSize,
    string? Sha256Hash,
    byte[] Content,
    string? Description);
