using System.Net;

namespace TransferApi.Api.Domain.Exceptions;

/// <summary>
/// The supplied <c>X-Idempotency-Key</c> has already been used for a <em>different</em> request body.
/// Replaying the stored response would be wrong (it answers a different question) and executing the
/// new body would break the client's idempotency contract, so the only safe answer is 409.
/// </summary>
public sealed class IdempotencyConflictException(string idempotencyKey, string originalTransactionId)
    : TransferApiException(
        $"Idempotency key {idempotencyKey} was already used for a different request " +
        $"(transaction {originalTransactionId}). Use a new key for a new transfer.")
{
    public string IdempotencyKey { get; } = idempotencyKey;

    public string OriginalTransactionId { get; } = originalTransactionId;

    public override string ErrorCode => "IDEMPOTENCY_KEY_CONFLICT";

    public override HttpStatusCode StatusCode => HttpStatusCode.Conflict;
}
