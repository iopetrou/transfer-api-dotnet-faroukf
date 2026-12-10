using TransferApi.Api.Contracts;
using TransferApi.Api.Domain;

namespace TransferApi.Api.Services;

/// <summary>Result of a transfer request, and whether it actually moved money.</summary>
/// <param name="Transaction">The transaction record, freshly committed or replayed.</param>
/// <param name="WasReplayed">
/// True when an <c>X-Idempotency-Key</c> matched an earlier request and this call returned that
/// earlier result without touching any balance. The controller uses it to answer 200 instead of
/// 201, so a client can tell a retry that was absorbed from one that created something.
/// </param>
public sealed record TransferOutcome(Transaction Transaction, bool WasReplayed);

public interface ITransferService
{
    /// <summary>
    /// Moves <paramref name="request"/>'s amount between the two accounts atomically.
    /// </summary>
    /// <param name="request">The validated transfer to perform.</param>
    /// <param name="idempotencyKey">
    /// Optional <c>X-Idempotency-Key</c>. When supplied, a repeat of the same request returns the
    /// original transaction instead of transferring again.
    /// </param>
    /// <param name="cancellationToken">Aborts the attempt; nothing partially applied is committed.</param>
    Task<TransferOutcome> TransferAsync(
        TransferRequest request,
        string? idempotencyKey,
        CancellationToken cancellationToken = default);

    /// <summary>Reads a transaction by id.</summary>
    /// <param name="transactionId">Id returned by <see cref="TransferAsync"/>.</param>
    /// <param name="cancellationToken">Aborts the read.</param>
    /// <exception cref="Domain.Exceptions.TransactionNotFoundException">No such transaction.</exception>
    Task<Transaction> GetTransactionAsync(string transactionId, CancellationToken cancellationToken = default);
}
