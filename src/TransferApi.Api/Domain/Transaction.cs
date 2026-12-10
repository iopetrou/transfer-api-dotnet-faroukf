namespace TransferApi.Api.Domain;

/// <summary>
/// Immutable audit record of one transfer attempt. <see cref="FromAccountBalance"/> and
/// <see cref="ToAccountBalance"/> capture the balances as they stood when the attempt resolved,
/// which is what makes the ledger reconstructable after the fact.
/// </summary>
public class Transaction
{
    public required string TransactionId { get; init; }

    public required string FromAccountId { get; init; }

    public required string ToAccountId { get; init; }

    public required decimal Amount { get; init; }

    public required string Currency { get; init; }

    public string? Description { get; init; }

    public required TransferStatus Status { get; init; }

    public required DateTime Timestamp { get; init; }

    public required decimal FromAccountBalance { get; init; }

    public required decimal ToAccountBalance { get; init; }

    /// <summary>Populated for <see cref="TransferStatus.Failed"/> rows so the audit trail says why.</summary>
    public string? FailureReason { get; init; }

    /// <summary>Generates an opaque, unguessable transaction id that fits the 50-char column.</summary>
    public static string NewId() => $"TXN-{Guid.NewGuid():N}";
}
