using Microsoft.EntityFrameworkCore.Storage;

namespace TransferApi.Api.Infrastructure.Persistence;

/// <summary>
/// The transaction boundary, opened explicitly in code so the span that must be atomic is visible
/// at the call site.
/// </summary>
public interface IUnitOfWork
{
    /// <summary>
    /// Opens a transaction intended to write, taking the write lock up front where the provider
    /// supports it. Dispose without committing to roll back.
    /// </summary>
    Task<IDbContextTransaction> BeginWriteTransactionAsync(CancellationToken cancellationToken = default);

    /// <summary>Flushes tracked changes. Throws on a lost optimistic-concurrency race.</summary>
    Task SaveChangesAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Drops all tracked entities and their cached original values.
    /// </summary>
    void ForgetTrackedChanges();
}
