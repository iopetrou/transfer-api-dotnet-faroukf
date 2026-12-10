using Microsoft.EntityFrameworkCore;
using TransferApi.Api.Domain;

namespace TransferApi.Api.Infrastructure.Persistence;

public interface ITransactionRepository
{
    Task<Transaction?> FindAsync(string transactionId, CancellationToken cancellationToken = default);

    void Add(Transaction transaction);
}

/// <inheritdoc cref="ITransactionRepository"/>
public sealed class TransactionRepository(BankDbContext context) : ITransactionRepository
{
    /// <summary>
    /// Reads without tracking: transaction rows are immutable, so there is nothing to write back
    /// and no reason to pay for change-tracking snapshots.
    /// </summary>
    public Task<Transaction?> FindAsync(string transactionId, CancellationToken cancellationToken = default)
        => context.Transactions
            .AsNoTracking()
            .FirstOrDefaultAsync(t => t.TransactionId == transactionId, cancellationToken);

    /// <summary>
    /// Stages an insert. Nothing hits the database until <see cref="IUnitOfWork.SaveChangesAsync"/>.
    /// </summary>
    public void Add(Transaction transaction) => context.Transactions.Add(transaction);
}
