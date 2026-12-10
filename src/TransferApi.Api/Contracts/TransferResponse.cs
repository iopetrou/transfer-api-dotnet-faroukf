using TransferApi.Api.Domain;

namespace TransferApi.Api.Contracts;

/// <summary>Representation of a transfer, returned by both endpoints.</summary>
/// <remarks>
/// TODO(candidate): the shape is declared so the solution compiles. Implement the <c>From</c>
/// mapping below. See the README, section "2. TransferResponse".
/// </remarks>
public sealed record TransferResponse
{
    public required string TransactionId { get; init; }

    public required string FromAccountId { get; init; }

    public required string ToAccountId { get; init; }

    public required decimal Amount { get; init; }

    public required string Currency { get; init; }

    public string? Description { get; init; }

    public required TransferStatus Status { get; init; }

    public required DateTime Timestamp { get; init; }

    /// <summary>Source balance after the transfer resolved.</summary>
    public required decimal FromAccountBalance { get; init; }

    /// <summary>Destination balance after the transfer resolved.</summary>
    public required decimal ToAccountBalance { get; init; }

    /// <summary>Why the transfer failed. Null for completed transfers.</summary>
    public string? FailureReason { get; init; }

    /// <summary>Projects a domain <see cref="Transaction"/> onto the wire contract.</summary>
    /// <remarks>
    /// TODO(candidate): <see cref="Transaction"/> carries exactly these eleven members, so this is a
    /// 1:1 mapping. The compiler will tell you if you miss a required one.
    /// </remarks>
    public static TransferResponse From(Transaction transaction) =>
        throw new NotImplementedException("TODO(candidate): map the domain Transaction onto this response.");
}
