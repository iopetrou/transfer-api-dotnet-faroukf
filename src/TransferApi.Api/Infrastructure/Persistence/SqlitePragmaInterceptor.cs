using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace TransferApi.Api.Infrastructure.Persistence;

/// <summary>
/// Applies the per-connection SQLite settings the transfer logic depends on. Pragmas are scoped to
/// a connection (not the database file), so they have to be re-applied every time one is opened —
/// which, with connection pooling, is not something you can do once at startup.
/// </summary>
public sealed class SqlitePragmaInterceptor : DbConnectionInterceptor
{
    private const string Pragmas =
        // Enforce the foreign keys declared in the model. SQLite ignores them unless asked.
        "PRAGMA foreign_keys = ON;" +
        // Write-ahead logging lets readers run while a writer holds the write lock, instead of
        // blocking every GET behind an in-flight transfer.
        "PRAGMA journal_mode = WAL;" +
        // Without this, a second writer fails instantly with SQLITE_BUSY. With it, SQLite waits
        // inside the engine for the lock, so concurrent transfers queue instead of erroring.
        "PRAGMA busy_timeout = 5000;";

    public override void ConnectionOpened(DbConnection connection, ConnectionEndEventData eventData)
        => Apply(connection);

    public override Task ConnectionOpenedAsync(
        DbConnection connection,
        ConnectionEndEventData eventData,
        CancellationToken cancellationToken = default)
    {
        Apply(connection);
        return Task.CompletedTask;
    }

    private static void Apply(DbConnection connection)
    {
        using var command = connection.CreateCommand();
        command.CommandText = Pragmas;
        command.ExecuteNonQuery();
    }
}
