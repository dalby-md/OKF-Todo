using System.Data;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Photino.Okf_Todo.Data;

namespace Photino.Okf_Todo.Services;

public sealed partial class AutomaticBackupService(
    AppDbContext dbContext,
    AppPreferenceService preferenceService,
    DatabaseBackupService backupService,
    IAutomaticBackupDirectoryPicker directoryPicker,
    TimeProvider timeProvider,
    ILogger<AutomaticBackupService> logger)
{
    public const string DailyFilePrefix = "okf-todo-daily-";
    public const string LatestFileName = "okf-todo-latest.db";
    public const string DefaultSubdirectoryName = "Backups";

    private static readonly Regex DailyFileNamePattern = CreateDailyFileNameRegex();

    public async Task<AutomaticBackupStatusDto> GetStatusAsync(CancellationToken cancellationToken = default)
    {
        var preference = await preferenceService.GetAutomaticBackupPreferenceAsync(cancellationToken);
        return BuildStatusDto(preference, cancelled: false);
    }

    public async Task<AutomaticBackupStatusDto> UpdateSettingsAsync(
        AutomaticBackupSettingsSaveRequest request,
        CancellationToken cancellationToken = default)
    {
        var updated = await preferenceService.SaveAutomaticBackupSettingsAsync(request, cancellationToken);
        if (updated.Enabled)
        {
            await RunScheduledCheckAsync(cancellationToken);
            updated = await preferenceService.GetAutomaticBackupPreferenceAsync(cancellationToken);
        }

        return BuildStatusDto(updated, cancelled: false);
    }

    public async Task<AutomaticBackupStatusDto> ChooseDirectoryAsync(CancellationToken cancellationToken = default)
    {
        var current = await preferenceService.GetAutomaticBackupPreferenceAsync(cancellationToken);
        var initialDirectory = ResolveExistingInitialDirectory(current.CustomDirectory);
        var selectedDirectory = await directoryPicker.PickDirectoryAsync(initialDirectory, cancellationToken);
        if (string.IsNullOrWhiteSpace(selectedDirectory))
        {
            return BuildStatusDto(current, cancelled: true);
        }

        var trimmed = selectedDirectory.Trim();
        if (!Path.IsPathFullyQualified(trimmed) || !Directory.Exists(trimmed))
        {
            throw new ValidationException("Choose an existing folder for automatic backups.", "directory");
        }

        var normalizedDirectory = AppPreferenceService.NormalizeDirectoryPath(trimmed);
        if (TryGetActiveDatabasePath(out var activeDatabasePath)
            && string.Equals(normalizedDirectory, activeDatabasePath, StringComparison.OrdinalIgnoreCase))
        {
            throw new ValidationException("Automatic backup folder cannot be the active database file.", "directory");
        }

        VerifyDirectoryWritable(normalizedDirectory);

        var updated = await preferenceService.SaveAutomaticBackupDirectoryAsync(normalizedDirectory, cancellationToken);
        if (updated.Enabled)
        {
            await RunScheduledCheckAsync(cancellationToken);
            updated = await preferenceService.GetAutomaticBackupPreferenceAsync(cancellationToken);
        }

        return BuildStatusDto(updated, cancelled: false);
    }

    public async Task<AutomaticBackupRunResult> RunScheduledCheckAsync(CancellationToken cancellationToken = default)
    {
        var preference = await preferenceService.GetAutomaticBackupPreferenceAsync(cancellationToken);
        if (!preference.Enabled)
        {
            return AutomaticBackupRunResult.SkippedResult;
        }

        if (!TryGetActiveDatabasePath(out var activeDatabasePath))
        {
            return AutomaticBackupRunResult.SkippedResult;
        }

        var effectiveDirectory = ResolveEffectiveDirectory(activeDatabasePath, preference.CustomDirectory);
        var localDate = timeProvider.GetLocalNow().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var dailyFileName = $"{DailyFilePrefix}{localDate}.db";
        var dailyFilePath = Path.Combine(effectiveDirectory, dailyFileName);

        try
        {
            if (File.Exists(dailyFilePath))
            {
                PruneOldDailyBackups(effectiveDirectory, preference.RetentionCount);
                return AutomaticBackupRunResult.SkippedResult;
            }

            var (hasWorkData, currentFingerprint) = await ComputeDatabaseFingerprintAsync(cancellationToken);
            if (!hasWorkData && string.IsNullOrWhiteSpace(preference.LastBackupFingerprint))
            {
                return AutomaticBackupRunResult.SkippedResult;
            }

            var directoryHasExistingAutoBackup = DirectoryHasAnyAutomaticBackup(effectiveDirectory);
            if (directoryHasExistingAutoBackup
                && !string.IsNullOrWhiteSpace(preference.LastBackupFingerprint)
                && string.Equals(currentFingerprint, preference.LastBackupFingerprint, StringComparison.Ordinal))
            {
                PruneOldDailyBackups(effectiveDirectory, preference.RetentionCount);
                return AutomaticBackupRunResult.SkippedResult;
            }

            await backupService.CreateAutomaticSnapshotAsync(dailyFilePath, cancellationToken);
            PruneOldDailyBackups(effectiveDirectory, preference.RetentionCount);
            await preferenceService.RecordAutomaticBackupSuccessAsync(
                timeProvider.GetUtcNow(),
                dailyFileName,
                currentFingerprint,
                cancellationToken);

            logger.LogInformation(
                "Created daily automatic SQLite backup {BackupFileName} in {BackupDirectory}.",
                dailyFileName,
                effectiveDirectory);

            return new AutomaticBackupRunResult(AutomaticBackupRunOutcome.Created, dailyFilePath, null);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            var friendlyError = BuildFriendlyBackupErrorMessage(effectiveDirectory, exception);
            logger.LogWarning(
                exception,
                "Daily automatic SQLite backup failed for directory {BackupDirectory}.",
                effectiveDirectory);
            await TryRecordFailureAsync(friendlyError);
            return new AutomaticBackupRunResult(AutomaticBackupRunOutcome.Failed, null, friendlyError);
        }
    }

    public async Task<AutomaticBackupRunResult> RunCloseSnapshotIfDirtyAsync(
        CancellationToken cancellationToken = default)
    {
        AutomaticBackupPreferenceDto preference;
        try
        {
            preference = await preferenceService.GetAutomaticBackupPreferenceAsync(CancellationToken.None);
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Could not read automatic backup preferences during shutdown.");
            return AutomaticBackupRunResult.SkippedResult;
        }

        if (!preference.Enabled || !TryGetActiveDatabasePath(out var activeDatabasePath))
        {
            return AutomaticBackupRunResult.SkippedResult;
        }

        var effectiveDirectory = ResolveEffectiveDirectory(activeDatabasePath, preference.CustomDirectory);
        var latestFilePath = Path.Combine(effectiveDirectory, LatestFileName);

        try
        {
            var (hasWorkData, currentFingerprint) = await ComputeDatabaseFingerprintAsync(cancellationToken);
            if (!hasWorkData && string.IsNullOrWhiteSpace(preference.LastBackupFingerprint))
            {
                return AutomaticBackupRunResult.SkippedResult;
            }

            if (!string.IsNullOrWhiteSpace(preference.LastBackupFingerprint)
                && string.Equals(currentFingerprint, preference.LastBackupFingerprint, StringComparison.Ordinal))
            {
                return AutomaticBackupRunResult.SkippedResult;
            }

            await backupService.CreateAutomaticSnapshotAsync(latestFilePath, cancellationToken);
            await preferenceService.RecordAutomaticBackupSuccessAsync(
                timeProvider.GetUtcNow(),
                LatestFileName,
                currentFingerprint,
                CancellationToken.None);

            logger.LogInformation(
                "Updated rolling close SQLite backup {BackupFileName} in {BackupDirectory}.",
                LatestFileName,
                effectiveDirectory);

            return new AutomaticBackupRunResult(AutomaticBackupRunOutcome.Created, latestFilePath, null);
        }
        catch (OperationCanceledException)
        {
            var timeoutError = $"Close backup timed out writing to {effectiveDirectory}.";
            logger.LogWarning("Rolling close SQLite backup timed out for directory {BackupDirectory}.", effectiveDirectory);
            await TryRecordFailureAsync(timeoutError);
            return new AutomaticBackupRunResult(AutomaticBackupRunOutcome.Failed, null, timeoutError);
        }
        catch (Exception exception)
        {
            var friendlyError = BuildFriendlyBackupErrorMessage(effectiveDirectory, exception);
            logger.LogWarning(
                exception,
                "Rolling close SQLite backup failed for directory {BackupDirectory}.",
                effectiveDirectory);
            await TryRecordFailureAsync(friendlyError);
            return new AutomaticBackupRunResult(AutomaticBackupRunOutcome.Failed, null, friendlyError);
        }
    }

    internal static void PruneOldDailyBackups(string directory, int retentionCount)
    {
        if (!Directory.Exists(directory))
        {
            return;
        }

        var keepCount = Math.Max(1, retentionCount);
        var dailyFiles = Directory.EnumerateFiles(directory, $"{DailyFilePrefix}*.db", SearchOption.TopDirectoryOnly)
            .Select(path => new { Path = path, FileName = Path.GetFileName(path) })
            .Where(item => DailyFileNamePattern.IsMatch(item.FileName))
            .OrderByDescending(item => item.FileName, StringComparer.OrdinalIgnoreCase)
            .ToList();

        foreach (var staleFile in dailyFiles.Skip(keepCount))
        {
            try
            {
                File.Delete(staleFile.Path);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // Leave locked or read-only files for the next prune cycle rather than failing the new backup.
            }
        }
    }

    internal async Task<(bool HasWorkData, string Fingerprint)> ComputeDatabaseFingerprintAsync(
        CancellationToken cancellationToken)
    {
        var connection = dbContext.Database.GetDbConnection() as SqliteConnection
            ?? throw new InvalidOperationException("The application database is not a SQLite database.");

        var openedHere = connection.State != ConnectionState.Open;
        if (openedHere)
        {
            await connection.OpenAsync(cancellationToken);
        }

        try
        {
            await using var command = connection.CreateCommand();
            command.CommandText = """
                SELECT
                    (SELECT COUNT(*) FROM TaskItems) + (SELECT COUNT(*) FROM Issues) AS WorkCount,
                    (SELECT COUNT(*) || ':' || COALESCE(MAX(Id), 0) || ':' || COALESCE(MAX(UpdatedAt), '') || ':' || COALESCE(SUM(IsStarred), 0) || ':' || COALESCE(SUM(CASE WHEN DeletedAt IS NOT NULL THEN 1 ELSE 0 END), 0) FROM TaskItems)
                    || '|' || (SELECT COUNT(*) || ':' || COALESCE(MAX(Id), 0) || ':' || COALESCE(MAX(UpdatedAt), '') || ':' || COALESCE(SUM(SortOrder), 0) FROM TaskLists)
                    || '|' || (SELECT COUNT(*) || ':' || COALESCE(MAX(Id), 0) || ':' || COALESCE(MAX(UpdatedAt), '') || ':' || COALESCE(SUM(CASE WHEN ResolvedAt IS NULL THEN 1 ELSE 0 END), 0) FROM TaskWaitingFors)
                    || '|' || (SELECT COUNT(*) || ':' || COALESCE(MAX(Id), 0) || ':' || COALESCE(MAX(COALESCE(UpdatedAt, CreatedAt)), '') FROM TaskComments)
                    || '|' || (SELECT COUNT(*) || ':' || COALESCE(MAX(Id), 0) || ':' || COALESCE(MAX(CreatedAt), '') FROM TaskLogEntries)
                    || '|' || (SELECT COUNT(*) || ':' || COALESCE(MAX(Id), 0) || ':' || COALESCE(MAX(UpdatedAt), '') || ':' || COALESCE(SUM(IsCompleted), 0) || ':' || COALESCE(SUM(SortOrder), 0) FROM TaskChecklistItems)
                    || '|' || (SELECT COUNT(*) || ':' || COALESCE(MAX(Id), 0) || ':' || COALESCE(SUM(FileSize), 0) FROM TaskAttachments)
                    || '|' || (SELECT COUNT(*) || ':' || COALESCE(MAX(Id), 0) || ':' || COALESCE(SUM(LENGTH(ImageData)), 0) FROM Images)
                    || '|' || (SELECT COUNT(*) || ':' || COALESCE(MAX(Id), 0) FROM TaskTags)
                    || '|' || (SELECT COALESCE(GROUP_CONCAT(Value, ','), '') FROM (SELECT Value FROM TaskTags ORDER BY Id))
                    || '|' || (SELECT COUNT(*) || ':' || COALESCE(SUM(TaskId * 100003 + TaskTagId), 0) FROM TaskTaskTags)
                    || '|' || (SELECT COUNT(*) || ':' || COALESCE(MAX(Id), 0) || ':' || COALESCE(MAX(CreatedAt), '') FROM TaskRelations)
                    || '|' || (SELECT COUNT(*) || ':' || COALESCE(MAX(UpdatedAt), '') FROM TaskTypes)
                    || '|' || (SELECT COUNT(*) || ':' || COALESCE(MAX(UpdatedAt), '') FROM TaskStatuses)
                    || '|' || (SELECT COUNT(*) || ':' || COALESCE(MAX(UpdatedAt), '') FROM TaskPriorities)
                    || '|' || (SELECT COUNT(*) || ':' || COALESCE(MAX(UpdatedAt), '') FROM TaskSources)
                    || '|' || (SELECT COUNT(*) || ':' || COALESCE(MAX(UpdatedAt), '') FROM TaskRelationTypes)
                    || '|' || (SELECT COUNT(*) || ':' || COALESCE(MAX(Id), 0) || ':' || COALESCE(MAX(ModifiedUtc), '') FROM Issues)
                    AS Summary;
                """;

            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            if (!await reader.ReadAsync(cancellationToken))
            {
                return (false, string.Empty);
            }

            var workCount = reader.GetInt64(0);
            var summary = reader.GetString(1);
            var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(summary))).ToLowerInvariant();
            return (workCount > 0, hash);
        }
        finally
        {
            if (openedHere)
            {
                await connection.CloseAsync();
            }
        }
    }

    private AutomaticBackupStatusDto BuildStatusDto(AutomaticBackupPreferenceDto preference, bool cancelled)
    {
        var defaultDirectory = ResolveDefaultBackupDirectory();
        var isCustomDirectory = !string.IsNullOrWhiteSpace(preference.CustomDirectory);
        var effectiveDirectory = isCustomDirectory
            ? preference.CustomDirectory!
            : defaultDirectory;

        return new AutomaticBackupStatusDto(
            Enabled: preference.Enabled,
            EffectiveDirectory: effectiveDirectory,
            DefaultDirectory: defaultDirectory,
            IsCustomDirectory: isCustomDirectory,
            RetentionCount: preference.RetentionCount,
            RetentionOptions: AutomaticBackupRetentionCounts.All,
            LastBackupAtUtc: preference.LastBackupAtUtc,
            LastBackupFileName: preference.LastBackupFileName,
            LastError: preference.LastError,
            Cancelled: cancelled);
    }

    private string ResolveDefaultBackupDirectory()
    {
        if (TryGetActiveDatabasePath(out var activeDatabasePath))
        {
            return ResolveEffectiveDirectory(activeDatabasePath, customDirectory: null);
        }

        return Path.Combine(DatabasePathProvider.GetDataDirectory(), DefaultSubdirectoryName);
    }

    private static string ResolveEffectiveDirectory(string activeDatabasePath, string? customDirectory)
    {
        if (!string.IsNullOrWhiteSpace(customDirectory))
        {
            return AppPreferenceService.NormalizeDirectoryPath(customDirectory);
        }

        var activeDirectory = Path.GetDirectoryName(activeDatabasePath)
            ?? throw new InvalidOperationException("The active database path has no parent directory.");
        return AppPreferenceService.NormalizeDirectoryPath(Path.Combine(activeDirectory, DefaultSubdirectoryName));
    }

    private string? ResolveExistingInitialDirectory(string? customDirectory)
    {
        if (!string.IsNullOrWhiteSpace(customDirectory) && Directory.Exists(customDirectory))
        {
            return customDirectory;
        }

        var defaultDirectory = ResolveDefaultBackupDirectory();
        if (Directory.Exists(defaultDirectory))
        {
            return defaultDirectory;
        }

        var parentDirectory = Path.GetDirectoryName(defaultDirectory);
        return !string.IsNullOrWhiteSpace(parentDirectory) && Directory.Exists(parentDirectory)
            ? parentDirectory
            : null;
    }

    private bool TryGetActiveDatabasePath(out string activeDatabasePath)
    {
        activeDatabasePath = string.Empty;
        if (dbContext.Database.GetDbConnection() is not SqliteConnection sqliteConnection)
        {
            return false;
        }

        var dataSource = sqliteConnection.DataSource?.Trim();
        if (string.IsNullOrEmpty(dataSource)
            || string.Equals(dataSource, ":memory:", StringComparison.OrdinalIgnoreCase)
            || dataSource.StartsWith("file::memory:", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        activeDatabasePath = Path.GetFullPath(dataSource);
        return true;
    }

    private static bool DirectoryHasAnyAutomaticBackup(string directory)
    {
        if (!Directory.Exists(directory))
        {
            return false;
        }

        if (File.Exists(Path.Combine(directory, LatestFileName)))
        {
            return true;
        }

        return Directory.EnumerateFiles(directory, $"{DailyFilePrefix}*.db", SearchOption.TopDirectoryOnly)
            .Any(path => DailyFileNamePattern.IsMatch(Path.GetFileName(path)));
    }

    private static void VerifyDirectoryWritable(string directory)
    {
        var probePath = Path.Combine(directory, $".okf-todo-write-probe-{Guid.NewGuid():N}.tmp");
        try
        {
            using (var stream = new FileStream(probePath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                stream.WriteByte(0x4F);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new ValidationException(
                "OKF Todo cannot write to the selected backup folder.",
                "directory");
        }
        finally
        {
            try
            {
                if (File.Exists(probePath))
                {
                    File.Delete(probePath);
                }
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // Ignore best-effort probe cleanup failure.
            }
        }
    }

    private static string BuildFriendlyBackupErrorMessage(string directory, Exception exception)
    {
        return exception is DirectoryNotFoundException or IOException or UnauthorizedAccessException
            ? $"Could not write automatic backup to {directory}."
            : "Could not create automatic database backup.";
    }

    private async Task TryRecordFailureAsync(string errorMessage)
    {
        try
        {
            await preferenceService.RecordAutomaticBackupFailureAsync(errorMessage, CancellationToken.None);
        }
        catch (Exception recordException)
        {
            logger.LogWarning(recordException, "Could not persist automatic backup error status.");
        }
    }

    [GeneratedRegex(@"^okf-todo-daily-\d{4}-\d{2}-\d{2}\.db$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex CreateDailyFileNameRegex();
}

public sealed class AutomaticBackupCoordinator(
    IServiceProvider services,
    ILogger<AutomaticBackupCoordinator> logger) : IDisposable
{
    private static readonly TimeSpan DefaultInitialDelay = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan DefaultPeriodicInterval = TimeSpan.FromHours(1);
    private static readonly TimeSpan DefaultCloseTimeout = TimeSpan.FromSeconds(3);

    private readonly object syncRoot = new();
    private CancellationTokenSource? backgroundCts;
    private Task? backgroundTask;
    private bool disposed;

    public void Start(TimeSpan? initialDelay = null, TimeSpan? checkInterval = null)
    {
        lock (syncRoot)
        {
            if (disposed || backgroundTask is not null)
            {
                return;
            }

            backgroundCts = new CancellationTokenSource();
            var token = backgroundCts.Token;
            var startupDelay = initialDelay ?? DefaultInitialDelay;
            var interval = checkInterval ?? DefaultPeriodicInterval;

            backgroundTask = Task.Run(() => RunLoopAsync(startupDelay, interval, token), CancellationToken.None);
        }
    }

    public void RunWindowClosingBackup(TimeSpan? timeout = null)
    {
        StopBackgroundLoop();

        try
        {
            using var closeCts = new CancellationTokenSource(timeout ?? DefaultCloseTimeout);
            using var scope = services.CreateScope();
            scope.ServiceProvider
                .GetRequiredService<AutomaticBackupService>()
                .RunCloseSnapshotIfDirtyAsync(closeCts.Token)
                .GetAwaiter()
                .GetResult();
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Automatic close backup did not complete before window shutdown.");
        }
    }

    private async Task RunLoopAsync(
        TimeSpan initialDelay,
        TimeSpan checkInterval,
        CancellationToken cancellationToken)
    {
        try
        {
            if (initialDelay > TimeSpan.Zero)
            {
                await Task.Delay(initialDelay, cancellationToken);
            }

            await ExecuteScheduledCheckOnceAsync(cancellationToken);

            using var timer = new PeriodicTimer(checkInterval);
            while (await timer.WaitForNextTickAsync(cancellationToken))
            {
                await ExecuteScheduledCheckOnceAsync(cancellationToken);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Normal shutdown.
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Automatic backup background loop stopped unexpectedly.");
        }
    }

    private async Task ExecuteScheduledCheckOnceAsync(CancellationToken cancellationToken)
    {
        await using var scope = services.CreateAsyncScope();
        await scope.ServiceProvider
            .GetRequiredService<AutomaticBackupService>()
            .RunScheduledCheckAsync(cancellationToken);
    }

    private void StopBackgroundLoop()
    {
        CancellationTokenSource? ctsToCancel;
        lock (syncRoot)
        {
            ctsToCancel = backgroundCts;
            backgroundCts = null;
        }

        if (ctsToCancel is null)
        {
            return;
        }

        try
        {
            ctsToCancel.Cancel();
        }
        catch (ObjectDisposedException)
        {
        }
        finally
        {
            ctsToCancel.Dispose();
        }
    }

    public void Dispose()
    {
        lock (syncRoot)
        {
            if (disposed)
            {
                return;
            }

            disposed = true;
        }

        StopBackgroundLoop();
    }
}

public enum AutomaticBackupRunOutcome
{
    Skipped,
    Created,
    Failed
}

public sealed record AutomaticBackupRunResult(
    AutomaticBackupRunOutcome Outcome,
    string? FilePath,
    string? ErrorMessage)
{
    public static readonly AutomaticBackupRunResult SkippedResult = new(AutomaticBackupRunOutcome.Skipped, null, null);
}

public sealed record AutomaticBackupStatusDto(
    bool Enabled,
    string EffectiveDirectory,
    string DefaultDirectory,
    bool IsCustomDirectory,
    int RetentionCount,
    IReadOnlyList<int> RetentionOptions,
    DateTimeOffset? LastBackupAtUtc,
    string? LastBackupFileName,
    string? LastError,
    bool Cancelled);
