using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace TransferApi.Api.Infrastructure.Persistence;

/// <summary>
/// Persists money as an integer count of minor units (cents) rather than a floating column.
/// <para>
/// This is the storage half of the "never use <c>double</c> for money" rule. SQLite has no decimal
/// type: EF Core's default mapping stores <see cref="decimal"/> as <c>TEXT</c>, which is exact but
/// compares and sorts lexicographically — so a <c>CHECK (balance &gt;= 0)</c> constraint or a
/// <c>WHERE balance &gt;= @amount</c> predicate would be quietly wrong. A <c>NUMERIC</c> column is
/// worse still, because SQLite would coerce it to a 64-bit float and lose pennies. Integer minor
/// units are exact, compare correctly in SQL, and let the database enforce the
/// non-negative-balance invariant itself.
/// </para>
/// <para>
/// Conversion is lossless in both directions by design: a value carrying more precision than the
/// minor unit throws rather than rounding, because silently rounding someone's money is a defect.
/// Amounts are validated at the API edge (see <c>MonetaryAmountAttribute</c>), so that throw is a
/// backstop against a bug, not an expected path.
/// </para>
/// </summary>
public sealed class DecimalToCentsConverter : ValueConverter<decimal, long>
{
    /// <summary>Minor units per major unit. 100 for the 2-decimal currencies this API supports.</summary>
    public const int MinorUnitsPerUnit = 100;

    /// <summary>
    /// Zero at the minor unit's scale. Adding it raises the quotient's scale without changing its
    /// value (decimal addition adopts the larger operand scale), so 4900 comes back as
    /// <c>49.00</c> rather than <c>49</c> — matching <c>DECIMAL(19,2)</c> semantics on the wire.
    /// </summary>
    private const decimal MinorUnitZero = 0.00m;

    public DecimalToCentsConverter()
        : base(value => ToMinorUnits(value), minorUnits => FromMinorUnits(minorUnits))
    {
    }

    public static long ToMinorUnits(decimal value)
    {
        var scaled = value * MinorUnitsPerUnit;
        var truncated = decimal.Truncate(scaled);

        if (scaled != truncated)
        {
            throw new InvalidOperationException(
                $"Monetary value {value} has more precision than the minor unit " +
                $"(1/{MinorUnitsPerUnit}) and cannot be stored without loss.");
        }

        return decimal.ToInt64(truncated);
    }

    public static decimal FromMinorUnits(long minorUnits) =>
        minorUnits / (decimal)MinorUnitsPerUnit + MinorUnitZero;
}
