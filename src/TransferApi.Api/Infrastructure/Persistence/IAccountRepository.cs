using TransferApi.Api.Domain;

namespace TransferApi.Api.Infrastructure.Persistence;

public interface IAccountRepository
{
    /// <summary>Reads an account without locking. For queries that will not write.</summary>
    Task<Account?> FindAsync(string accountId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Reads an account for update, holding a lock on the row until the surrounding transaction
    /// resolves.
    /// <para>
    /// Must be called inside a transaction opened by
    /// <see cref="IUnitOfWork.BeginWriteTransactionAsync"/>, otherwise the lock is released
    /// immediately and the read is no safer than <see cref="FindAsync"/>.
    /// </para>
    /// </summary>
    Task<Account?> FindForUpdateAsync(string accountId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Reads several accounts for update in a fixed, sorted order.
    /// <para>
    /// The ordering is the point: if one transfer locks A then B while another locks B then A, they
    /// deadlock. Sorting the ids means every caller in the system takes locks in the same sequence,
    /// so the cycle cannot form.
    /// </para>
    /// </summary>
    Task<IReadOnlyList<Account>> FindForUpdateAsync(
        IEnumerable<string> accountIds,
        CancellationToken cancellationToken = default);
}
