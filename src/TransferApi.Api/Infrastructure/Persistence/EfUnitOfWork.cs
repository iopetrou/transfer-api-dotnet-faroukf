using System.Data;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace TransferApi.Api.Infrastructure.Persistence;

/// <inheritdoc cref="IUnitOfWork"/>
public sealed class EfUnitOfWork(BankDbContext context) : IUnitOfWork
{
    public async Task<IDbContextTransaction> BeginWriteTransactionAsync(
        CancellationToken cancellationToken = default)
    {
        if (!context.Database.IsSqlite())
        {
            // SQL Server / PostgreSQL take row locks on demand, so an ordinary transaction plus
            // the SELECT ... FOR UPDATE in AccountRepository is enough.
            return await context.Database.BeginTransactionAsync(cancellationToken);
        }

        var connection = (SqliteConnection)context.Database.GetDbConnection();
        if (connection.State != ConnectionState.Open)
        {
            await connection.OpenAsync(cancellationToken);
        }

        // SQLite's default BEGIN is *deferred*: the write lock is only taken at the first write.
        // Two transfers can therefore both read the accounts, then both try to upgrade to a write
        // lock — and the loser gets SQLITE_BUSY that waiting cannot fix, because the winner needs
        // the loser's read lock released before it can commit. That is a genuine deadlock, and
        // busy_timeout does not help.
        //
        // BEGIN IMMEDIATE takes the write lock at the start, which turns the deadlock into an
        // ordinary queue: the second transfer simply waits (up to busy_timeout) for the first to
        // commit. Combined with the pessimistic read in AccountRepository, that is SQLite's
        // equivalent of SELECT ... FOR UPDATE.
        var sqliteTransaction = connection.BeginTransaction(IsolationLevel.Serializable, deferred: false);

        var efTransaction = await context.Database.UseTransactionAsync(sqliteTransaction, cancellationToken)
            ?? throw new InvalidOperationException("EF Core declined to enlist in the SQLite transaction.");

        return new ExternalWriteTransaction(efTransaction, sqliteTransaction);
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken = default)
        => context.SaveChangesAsync(cancellationToken);

    public void ForgetTrackedChanges() => context.ChangeTracker.Clear();

    /// <summary>
    /// Owns both halves of a transaction that EF Core enlisted in but did not create.
    /// <para>
    /// <c>UseTransaction</c> hands back a wrapper marked "not owned", so disposing that wrapper
    /// clears the context's transaction state but deliberately leaves the underlying
    /// <see cref="SqliteTransaction"/> alone — which would keep the write lock held until garbage
    /// collection. This type disposes both, restoring the usual contract that disposing an
    /// uncommitted transaction rolls it back and releases the lock.
    /// </para>
    /// </summary>
    private sealed class ExternalWriteTransaction(
        IDbContextTransaction efTransaction,
        SqliteTransaction sqliteTransaction) : IDbContextTransaction
    {
        public Guid TransactionId => efTransaction.TransactionId;

        public void Commit() => efTransaction.Commit();

        public Task CommitAsync(CancellationToken cancellationToken = default)
            => efTransaction.CommitAsync(cancellationToken);

        public void Rollback() => efTransaction.Rollback();

        public Task RollbackAsync(CancellationToken cancellationToken = default)
            => efTransaction.RollbackAsync(cancellationToken);

        public void Dispose()
        {
            efTransaction.Dispose();
            sqliteTransaction.Dispose();
        }

        public async ValueTask DisposeAsync()
        {
            await efTransaction.DisposeAsync();
            await sqliteTransaction.DisposeAsync();
        }
    }
}
