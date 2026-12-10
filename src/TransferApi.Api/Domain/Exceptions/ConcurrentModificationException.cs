using System.Net;

namespace TransferApi.Api.Domain.Exceptions;

/// <summary>
/// Thrown when a transfer kept losing the optimistic-concurrency race after every retry was spent.
/// 409 tells the client the request was valid and is safe to retry — nothing was committed.
/// </summary>
public sealed class ConcurrentModificationException(int attempts, Exception? innerException = null)
    : TransferApiException(
        $"The transfer could not be completed after {attempts} attempts because the accounts were being " +
        "modified concurrently. The request is safe to retry.",
        innerException)
{
    public int Attempts { get; } = attempts;

    public override string ErrorCode => "CONCURRENT_MODIFICATION";

    public override HttpStatusCode StatusCode => HttpStatusCode.Conflict;
}
