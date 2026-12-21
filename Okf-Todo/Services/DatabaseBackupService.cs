using System.Data;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Photino.Okf_Todo.Data;

namespace Photino.Okf_Todo.Services;

public sealed class DatabaseBackupService(
    AppDbContext dbContext,
    IBackupDestinationPicker destinationPicker,
    AppPreferenceService preferenceService,
    ILogger<DatabaseBackupService> logger)
{
    private static readonly SemaphoreSlim BackupOperationGate = new(1, 1);

    public async Task<DatabaseBackupResult> CreateAsync(CancellationToken cancellationToken)
    {
        var suggestedFileName = $"okf-todo-backup-{DateTime.Now:yyyyMMdd-HHmm}.db";
        var initialDirectory = await preferenceService.GetBackupDirectoryAsync(cancellationToken);
        var selectedPath = await destinationPicker.PickAsync(
            suggestedFileName,
            initialDirectory,
            cancellationToken);
        if (string.IsNullOrWhiteSpace(selectedPath))
        {
            return new DatabaseBackupResult(true, null, null);
        }

        return await CreateAtPathAsync(
            selectedPath,
            rememberDirectory: true,
            cancellationToken);
    }

    public Task<DatabaseBackupResult> CreateSafetyBackupAsync(
        string destinationPath,
        CancellationToken cancellationToken)
    {
        return CreateAtPathAsync(
            destinationPath,
            rememberDirectory: false,
            cancellationToken);
    }

    public Task<DatabaseBackupResult> CreateAutomaticSnapshotAsync(
        string destinationPath,
        CancellationToken cancellationToken)
    {
        return CreateAtPathAsync(
            destinationPath,
            rememberDirectory: false,
            cancellationToken);
    }

    private async Task<DatabaseBackupResult> CreateAtPathAsync(
        string selectedPath,
        bool rememberDirectory,
        CancellationToken cancellationToken)
    {
        await BackupOperationGate.WaitAsync(cancellationToken);
        try
        {
            return await CreateAtPathCoreAsync(selectedPath, rememberDirectory, cancellationToken);
        }
        finally
        {
            BackupOperationGate.Release();
        }
    }

    private async Task<DatabaseBackupResult> CreateAtPathCoreAsync(
        string selectedPath,
        bool rememberDirectory,
        CancellationToken cancellationToken)
    {
        var destinationPath = Path.GetFullPath(selectedPath);
        var destinationDirectory = Path.GetDirectoryName(destinationPath)
            ?? throw new ValidationException("Backup destination is invalid.", "destinationPath");
        Directory.CreateDirectory(destinationDirectory);

        var temporaryPath = Path.Combine(
            destinationDirectory,
            $".{Path.GetFileName(destinationPath)}.{Guid.NewGuid():N}.tmp");

        try
        {
            var sourceConnection = GetSourceConnection();
            RejectSourceAsDestination(sourceConnection, destinationPath);

            var openedSourceConnection = sourceConnection.State != ConnectionState.Open;
            if (openedSourceConnection)
            {
                await sourceConnection.OpenAsync(cancellationToken);
            }

            try
            {
                await CreateAndValidateBackupAsync(sourceConnection, temporaryPath, cancellationToken);
            }
            finally
            {
                if (openedSourceConnection)
                {
                    await sourceConnection.CloseAsync();
                }
            }

            File.Move(temporaryPath, destinationPath, true);
            var fileSize = new FileInfo(destinationPath).Length;

            if (rememberDirectory)
            {
                try
                {
                    await preferenceService.SaveBackupDirectoryAsync(destinationDirectory, cancellationToken);
                }
                catch (Exception exception)
                {
                    logger.LogWarning(
                        exception,
                        "Database backup succeeded, but the backup directory preference could not be saved.");
                }
            }

            logger.LogInformation(
                "Created SQLite database backup at {BackupPath} with {BackupSize} bytes.",
                destinationPath,
                fileSize);

            return new DatabaseBackupResult(false, destinationPath, fileSize);
        }
        catch (ValidationException)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Could not create SQLite database backup at {BackupPath}.", destinationPath);
            throw new BridgeException("BackupFailed", "Could not create the database backup.");
        }
        finally
        {
            if (File.Exists(temporaryPath))
            {
                File.Delete(temporaryPath);
            }
        }
    }

    private SqliteConnection GetSourceConnection()
    {
        return dbContext.Database.GetDbConnection() as SqliteConnection
            ?? throw new InvalidOperationException("The application database is not a SQLite database.");
    }

    private static void RejectSourceAsDestination(SqliteConnection sourceConnection, string destinationPath)
    {
        if (string.IsNullOrWhiteSpace(sourceConnection.DataSource)
            || string.Equals(sourceConnection.DataSource, ":memory:", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var sourcePath = Path.GetFullPath(sourceConnection.DataSource);
        if (string.Equals(sourcePath, destinationPath, StringComparison.OrdinalIgnoreCase))
        {
            throw new ValidationException(
                "Choose a backup file other than the active database.",
                "destinationPath");
        }
    }

    private static async Task CreateAndValidateBackupAsync(
        SqliteConnection sourceConnection,
        string temporaryPath,
        CancellationToken cancellationToken)
    {
        var connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = temporaryPath,
            ForeignKeys = true,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Pooling = false
        }.ToString();

        await using var backupConnection = new SqliteConnection(connectionString);
        await backupConnection.OpenAsync(cancellationToken);
        sourceConnection.BackupDatabase(backupConnection);

        await using (var journalModeCommand = backupConnection.CreateCommand())
        {
            // Backups copied from an active WAL database inherit WAL header bytes unless switched
            // back to DELETE, which keeps exported .db backups portable for read-only inspection.
            journalModeCommand.CommandText = "PRAGMA journal_mode = DELETE;";
            _ = await journalModeCommand.ExecuteScalarAsync(cancellationToken);
        }

        await using var integrityCommand = backupConnection.CreateCommand();
        integrityCommand.CommandText = "PRAGMA quick_check;";
        var integrityResult = Convert.ToString(await integrityCommand.ExecuteScalarAsync(cancellationToken));
        if (!string.Equals(integrityResult, "ok", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException($"SQLite backup integrity check failed: {integrityResult}");
        }

        await using var schemaCommand = backupConnection.CreateCommand();
        schemaCommand.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = 'TaskItems';";
        var taskTableCount = Convert.ToInt64(await schemaCommand.ExecuteScalarAsync(cancellationToken));
        if (taskTableCount != 1)
        {
            throw new InvalidDataException("SQLite backup does not contain the task table.");
        }
    }
}

public sealed record DatabaseBackupResult(bool Cancelled, string? FilePath, long? FileSize);
