using System.ComponentModel.DataAnnotations;
using System.Globalization;

namespace TransferApi.Api.Contracts;

/// <summary>
/// Validates a <see cref="decimal"/> money field: strictly positive, within an upper bound, and no
/// more precision than the currency's minor unit allows.
/// <para>
/// The scale check matters because the value is persisted as integer minor units — accepting
/// <c>0.005</c> would mean silently rounding a customer's money, so it is rejected at the edge instead.
/// </para>
/// </summary>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Parameter)]
public sealed class MonetaryAmountAttribute : ValidationAttribute
{
    /// <summary>Decimal places allowed. 2 covers USD/EUR and every currency in this exercise.</summary>
    public int DecimalPlaces { get; init; } = 2;

    /// <summary>Upper bound, kept well inside <c>DECIMAL(19,2)</c> so persistence can never overflow.</summary>
    public decimal Maximum { get; init; } = 1_000_000_000_000m;

    protected override ValidationResult? IsValid(object? value, ValidationContext validationContext)
    {
        // Absence is [Required]'s job, not ours.
        if (value is null)
        {
            return ValidationResult.Success;
        }

        if (value is not decimal amount)
        {
            return Fail(validationContext, "must be a decimal number");
        }

        if (amount <= 0m)
        {
            return Fail(validationContext, "must be greater than zero");
        }

        if (amount > Maximum)
        {
            return Fail(validationContext, "must not exceed " + Maximum.ToString("N0", CultureInfo.InvariantCulture));
        }

        if (ScaleOf(amount) > DecimalPlaces)
        {
            return Fail(validationContext, "must have at most " + DecimalPlaces + " decimal places");
        }

        return ValidationResult.Success;
    }

    private ValidationResult Fail(ValidationContext context, string reason)
    {
        var name = context.MemberName ?? context.DisplayName;

        // The message names the field back to the client, so it uses the camelCase name the client
        // actually sent ("amount"), not the CLR property name ("Amount").
        var jsonName = char.IsUpper(name[0]) ? char.ToLowerInvariant(name[0]) + name[1..] : name;

        return new ValidationResult(ErrorMessage ?? $"{jsonName} {reason}.", [name]);
    }

    /// <summary>
    /// Reads the scale straight out of the decimal's representation, so <c>1.10</c> (scale 2) is
    /// accepted while <c>1.001</c> (scale 3) is not.
    /// </summary>
    private static int ScaleOf(decimal value) => (decimal.GetBits(value)[3] >> 16) & 0xFF;
}
