using System.Data;
using System.Data.Common;
using System.Globalization;
using System.Runtime.CompilerServices;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Photino.Okf_Todo.Data;

internal sealed class SqliteConnectionSetupInterceptor : DbConnectionInterceptor, IDbCommandInterceptor
{
    public const string CaseInsensitiveContainsFunctionName = "okf_contains_ci";
    public const int BusyTimeoutMilliseconds = 5000;

    private const string PendingDatabasePrefix = ".okf-todo.pending-";

    public static SqliteConnectionSetupInterceptor Instance { get; } = new();

    private static readonly ConditionalWeakTable<SqliteConnection, ConnectionSetupState> ConfiguredConnections = new();

    private SqliteConnectionSetupInterceptor()
    {
    }

    public override void ConnectionOpened(DbConnection connection, ConnectionEndEventData eventData)
    {
        EnsureConnectionConfigured(connection, hasActiveTransaction: false);
    }

    public override async Task ConnectionOpenedAsync(
        DbConnection connection,
        ConnectionEndEventData eventData,
        CancellationToken cancellationToken = default)
    {
        await EnsureConnectionConfiguredAsync(connection, hasActiveTransaction: false, cancellationToken);
    }

    public override void ConnectionClosed(DbConnection connection, ConnectionEndEventData eventData)
    {
        ResetConfigurationState(connection);
    }

    public override Task ConnectionClosedAsync(DbConnection connection, ConnectionEndEventData eventData)
    {
        ResetConfigurationState(connection);
        return Task.CompletedTask;
    }

    public InterceptionResult<DbDataReader> ReaderExecuting(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<DbDataReader> result)
    {
        EnsureConnectionConfigured(command.Connection, hasActiveTransaction: command.Transaction is not null);
        return result;
    }

    public async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<DbDataReader> result,
        CancellationToken cancellationToken = default)
    {
        await EnsureConnectionConfiguredAsync(
            command.Connection,
            hasActiveTransaction: command.Transaction is not null,
            cancellationToken);
        return result;
    }

    public InterceptionResult<int> NonQueryExecuting(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<int> result)
    {
        EnsureConnectionConfigured(command.Connection, hasActiveTransaction: command.Transaction is not null);
        return result;
    }

    public async ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        await EnsureConnectionConfiguredAsync(
            command.Connection,
            hasActiveTransaction: command.Transaction is not null,
            cancellationToken);
        return result;
    }

    public InterceptionResult<object> ScalarExecuting(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<object> result)
    {
        EnsureConnectionConfigured(command.Connection, hasActiveTransaction: command.Transaction is not null);
        return result;
    }

    public async ValueTask<InterceptionResult<object>> ScalarExecutingAsync(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<object> result,
        CancellationToken cancellationToken = default)
    {
        await EnsureConnectionConfiguredAsync(
            command.Connection,
            hasActiveTransaction: command.Transaction is not null,
            cancellationToken);
        return result;
    }

    private static void EnsureConnectionConfigured(DbConnection? connection, bool hasActiveTransaction)
    {
        if (!TryMarkForConfiguration(connection, out var sqliteConnection, out var builder))
        {
            return;
        }

        RegisterCaseInsensitiveContainsFunction(sqliteConnection);

        if (builder.Mode == SqliteOpenMode.ReadOnly)
        {
            return;
        }

        using var busyCommand = sqliteConnection.CreateCommand();
        busyCommand.CommandText = $"PRAGMA busy_timeout = {BusyTimeoutMilliseconds};";
        busyCommand.ExecuteNonQuery();

        if (!hasActiveTransaction && ShouldEnableWal(builder))
        {
            using var walCommand = sqliteConnection.CreateCommand();
            walCommand.CommandText = "PRAGMA journal_mode = WAL;";
            _ = walCommand.ExecuteScalar();
        }
    }

    private static async Task EnsureConnectionConfiguredAsync(
        DbConnection? connection,
        bool hasActiveTransaction,
        CancellationToken cancellationToken)
    {
        if (!TryMarkForConfiguration(connection, out var sqliteConnection, out var builder))
        {
            return;
        }

        RegisterCaseInsensitiveContainsFunction(sqliteConnection);

        if (builder.Mode == SqliteOpenMode.ReadOnly)
        {
            return;
        }

        await using var busyCommand = sqliteConnection.CreateCommand();
        busyCommand.CommandText = $"PRAGMA busy_timeout = {BusyTimeoutMilliseconds};";
        await busyCommand.ExecuteNonQueryAsync(cancellationToken);

        if (!hasActiveTransaction && ShouldEnableWal(builder))
        {
            await using var walCommand = sqliteConnection.CreateCommand();
            walCommand.CommandText = "PRAGMA journal_mode = WAL;";
            _ = await walCommand.ExecuteScalarAsync(cancellationToken);
        }
    }

    private static bool TryMarkForConfiguration(
        DbConnection? connection,
        out SqliteConnection sqliteConnection,
        out SqliteConnectionStringBuilder builder)
    {
        if (connection is not SqliteConnection candidate || candidate.State != ConnectionState.Open)
        {
            sqliteConnection = null!;
            builder = null!;
            return false;
        }

        sqliteConnection = candidate;
        var state = ConfiguredConnections.GetValue(sqliteConnection, static _ => new ConnectionSetupState());
        var attachStateChange = false;
        lock (state)
        {
            if (!state.IsStateChangeAttached)
            {
                state.IsStateChangeAttached = true;
                attachStateChange = true;
            }

            if (state.IsConfiguredForCurrentOpen)
            {
                builder = null!;
                return false;
            }

            state.IsConfiguredForCurrentOpen = true;
        }

        if (attachStateChange)
        {
            sqliteConnection.StateChange += OnConnectionStateChange;
        }

        builder = new SqliteConnectionStringBuilder(sqliteConnection.ConnectionString);
        return true;
    }

    private static void ResetConfigurationState(DbConnection? connection)
    {
        if (connection is SqliteConnection sqliteConnection &&
            ConfiguredConnections.TryGetValue(sqliteConnection, out var state))
        {
            lock (state)
            {
                state.IsConfiguredForCurrentOpen = false;
            }
        }
    }

    private static void OnConnectionStateChange(object? sender, StateChangeEventArgs args)
    {
        if (sender is not SqliteConnection sqliteConnection)
        {
            return;
        }

        if (args.CurrentState == ConnectionState.Open)
        {
            EnsureConnectionConfigured(sqliteConnection, hasActiveTransaction: false);
            return;
        }

        ResetConfigurationState(sqliteConnection);
    }

    private sealed class ConnectionSetupState
    {
        public bool IsConfiguredForCurrentOpen;
        public bool IsStateChangeAttached;
    }

    internal static void RegisterCaseInsensitiveContainsFunction(SqliteConnection connection)
    {
        connection.CreateFunction(
            CaseInsensitiveContainsFunctionName,
            static (string? value, string? search) => EvaluateCaseInsensitiveContains(value, search),
            isDeterministic: true);
    }

    internal static bool EvaluateCaseInsensitiveContains(string? value, string? search)
    {
        if (string.IsNullOrEmpty(value) || string.IsNullOrEmpty(search))
        {
            return false;
        }

        return CultureInfo.InvariantCulture.CompareInfo.IndexOf(
            value,
            search,
            CompareOptions.IgnoreCase) >= 0;
    }

    private static bool ShouldEnableWal(SqliteConnectionStringBuilder builder)
    {
        if (builder.Mode is SqliteOpenMode.Memory or SqliteOpenMode.ReadOnly)
        {
            return false;
        }

        var dataSource = builder.DataSource?.Trim();
        if (string.IsNullOrEmpty(dataSource)
            || string.Equals(dataSource, ":memory:", StringComparison.OrdinalIgnoreCase)
            || dataSource.StartsWith("file::memory:", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var fileName = Path.GetFileName(dataSource);
        if (fileName.StartsWith(PendingDatabasePrefix, StringComparison.Ordinal))
        {
            return false;
        }

        return true;
    }
}
