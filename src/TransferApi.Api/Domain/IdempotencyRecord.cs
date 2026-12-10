namespace TransferApi.Api.Domain;

/// <summary>
/// Binds a client-supplied <c>X-Idempotency-Key</c> to the transaction it produced.
/// </summary>
public class IdempotencyRecord
{
    public required string IdempotencyKey { get; init; }

    /// <summary>
    /// Fingerprint of the request that used the key (at most 64 characters).
    /// </summary>
    public required string RequestHash { get; init; }

    public required string TransactionId { get; init; }

    public required DateTime CreatedAt { get; init; }
}
