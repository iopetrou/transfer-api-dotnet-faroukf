using TransferApi.Api.Contracts;
using TransferApi.Api.Domain;
using TransferApi.Api.Infrastructure.Persistence;

namespace TransferApi.Api.Services;

/// <inheritdoc cref="ITransferService"/>
/// <remarks>
/// TODO(candidate): this is where the transfer actually happens. Both methods are declared and
/// registered in DI; the logic is yours to write. See the README, section "4. TransferService",
/// for the full list of requirements.
/// <para>
/// The six dependencies below are registered and tested already; do not go around them to the
/// <c>DbContext</c>.
/// </para>
/// <list type="bullet">
///   <item><c>accounts.FindForUpdateAsync(ids, ct)</c> — loads accounts under a write lock.
///   <c>accounts.FindAsync(id, ct)</c> reads without locking.</item>
///   <item><c>transactions.Add(transaction)</c> / <c>transactions.FindAsync(id, ct)</c> — the ledger.</item>
///   <item><c>idempotencyStore.Add(record)</c> / <c>idempotencyStore.FindAsync(key, ct)</c> — the
///   <c>X-Idempotency-Key</c> table, keyed on the key with the request fingerprint alongside it.</item>
///   <item><c>unitOfWork.BeginWriteTransactionAsync(ct)</c>, <c>SaveChangesAsync(ct)</c>,
///   <c>ForgetTrackedChanges()</c>. Dispose a transaction without committing to roll it back.</item>
///   <item><c>timeProvider.GetUtcNow().UtcDateTime</c> — the clock. Never <c>DateTime.UtcNow</c>.</item>
///   <item><c>logger</c>.</item>
/// </list>
/// <para>
/// Also provided: <c>Account.Debit</c>/<c>Credit</c> keep the non-negative balance invariant and
/// throw <c>InsufficientFundsException</c> themselves; <c>Transaction.NewId()</c> mints ids;
/// <c>TransientFailure.IsConcurrencyConflict(exception)</c> recognises a lost concurrency race; and
/// every business rule already has an exception carrying its own error code and HTTP status.
/// </para>
/// </remarks>
public sealed class TransferService(
    IAccountRepository accounts,
    ITransactionRepository transactions,
    IIdempotencyStore idempotencyStore,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider,
    ILogger<TransferService> logger) : ITransferService
{
    /// <inheritdoc />
    /// <remarks>
    /// TODO(candidate): atomic, correct under concurrency, exactly-once per idempotency key, bounded
    /// under contention, and audited when rejected. See the README for each guarantee.
    /// </remarks>
    public Task<TransferOutcome> TransferAsync(
        TransferRequest request,
        string? idempotencyKey,
        CancellationToken cancellationToken = default) =>
        throw new NotImplementedException("TODO(candidate): implement the transfer.");

    /// <inheritdoc />
    /// <remarks>TODO(candidate): read it, or reject an unknown id with the matching exception.</remarks>
    public Task<Transaction> GetTransactionAsync(
        string transactionId,
        CancellationToken cancellationToken = default) =>
        throw new NotImplementedException("TODO(candidate): read the transaction by id.");
}
