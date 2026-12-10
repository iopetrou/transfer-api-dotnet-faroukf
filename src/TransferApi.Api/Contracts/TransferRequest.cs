using System.ComponentModel.DataAnnotations;

namespace TransferApi.Api.Contracts;

/// <summary>Body of <c>POST /api/v1/transactions/transfer</c>.</summary>
/// <remarks>
/// TODO(candidate): the shape is declared so the solution compiles; the behaviour is yours to write.
/// <list type="number">
///   <item>Add validation constraints to the properties below.</item>
///   <item>Implement <c>RequireAmount</c>, <c>ComputeFingerprint</c> and <c>Validate</c>.</item>
/// </list>
/// See the README, section "1. TransferRequest", for the exact requirements.
/// </remarks>
public sealed class TransferRequest : IValidatableObject
{
    /// <summary>Account the money leaves. Example: <c>ACC-001</c>.</summary>
    // TODO(candidate): must be present and non-empty, at most 50 characters.
    public string FromAccountId { get; init; } = string.Empty;

    /// <summary>Account the money arrives at. Example: <c>ACC-002</c>.</summary>
    // TODO(candidate): must be present and non-empty, at most 50 characters.
    public string ToAccountId { get; init; } = string.Empty;

    /// <summary>
    /// Amount to move, in <see cref="Currency"/>. Nullable so that a missing field fails validation
    /// instead of defaulting to 0 — see the README, section "1. TransferRequest".
    /// </summary>
    // TODO(candidate): must be present, positive, at most 2 decimal places, at most 1,000,000,000,000.
    public decimal? Amount { get; init; }

    /// <summary>ISO-4217 alphabetic currency code, upper case. Example: <c>USD</c>.</summary>
    // TODO(candidate): must be present and exactly three upper-case letters.
    public string Currency { get; init; } = string.Empty;

    /// <summary>Free-text reference kept with the transaction record.</summary>
    // TODO(candidate): optional, at most 255 characters.
    public string? Description { get; init; }

    /// <summary>
    /// Non-null <see cref="Amount"/>, safe to call once validation has passed.
    /// </summary>
    /// <remarks>
    /// A method rather than a computed property on purpose: MVC's validation visitor reads every
    /// property of the model, so a property that throws when <see cref="Amount"/> is null would turn
    /// a missing field — the very thing validation exists to report as a 400 — into a 500.
    /// </remarks>
    public decimal RequireAmount() =>
        throw new NotImplementedException("TODO(candidate): return the non-null Amount, or throw if it is absent.");

    /// <summary>
    /// Stable fingerprint of this request's business content, used to tell an honest retry of an
    /// <c>X-Idempotency-Key</c> apart from the key being reused for a different transfer.
    /// </summary>
    /// <remarks>
    /// TODO(candidate): must be deterministic; must treat <c>100</c> and <c>100.00</c> as the same
    /// request; must change if any of the five fields changes; must distinguish a missing description
    /// from an empty one; and no value in one field may make two different requests hash alike.
    /// </remarks>
    public string ComputeFingerprint() =>
        throw new NotImplementedException("TODO(candidate): hash the five business fields into a stable fingerprint.");

    /// <summary>
    /// Cross-field rules. Belongs here rather than in the service so the client gets a 400 naming the
    /// offending fields.
    /// </summary>
    /// <remarks>
    /// TODO(candidate): reject a transfer whose source and destination are the same account. The
    /// message must say the accounts have to be different, and must name both fields.
    /// </remarks>
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext) =>
        throw new NotImplementedException("TODO(candidate): implement the same-account cross-field rule.");
}
