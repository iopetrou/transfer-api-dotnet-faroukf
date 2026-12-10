using System.Globalization;
using TransferApi.Api.Infrastructure.Persistence;

namespace TransferApi.Tests.Unit;

/// <summary>
/// The decimal-to-minor-unit conversion every balance passes through. If this is lossy, every other
/// guarantee in the API is worthless.
/// </summary>
public sealed class MoneyStorageTests
{
    [Theory]
    [InlineData(0, 0L)]
    [InlineData(0.01, 1L)]
    [InlineData(1, 100L)]
    [InlineData(49.00, 4_900L)]
    [InlineData(5_000.00, 500_000L)]
    [InlineData(1_000_000_000_000.00, 100_000_000_000_000L)]
    [InlineData(-12.34, -1_234L)]
    public void Amounts_round_trip_exactly(decimal amount, long expectedMinorUnits)
    {
        var minorUnits = DecimalToCentsConverter.ToMinorUnits(amount);

        Assert.Equal(expectedMinorUnits, minorUnits);
        Assert.Equal(amount, DecimalToCentsConverter.FromMinorUnits(minorUnits));
    }

    [Fact]
    public void A_whole_amount_comes_back_at_cent_scale()
    {
        // Matters on the wire: DECIMAL(19,2) renders as 49.00, and System.Text.Json writes a
        // decimal at its own scale, so the scale is part of the API's contract.
        var value = DecimalToCentsConverter.FromMinorUnits(4_900);

        Assert.Equal("49.00", value.ToString(CultureInfo.InvariantCulture));
        Assert.Equal(2, ScaleOf(value));
    }

    private static int ScaleOf(decimal value) => (decimal.GetBits(value)[3] >> 16) & 0xFF;

    [Theory]
    [InlineData(0.001)]
    [InlineData(10.005)]
    [InlineData(0.999)]
    public void Precision_finer_than_a_cent_is_refused_rather_than_rounded(decimal amount)
    {
        // Silently rounding here is the classic way a ledger drifts away from reality.
        Assert.Throws<InvalidOperationException>(() => DecimalToCentsConverter.ToMinorUnits(amount));
    }

    [Fact]
    public void Repeated_cent_additions_do_not_drift()
    {
        // The same loop over a double lands on 0.9999999999999999 instead of 1.
        var total = 0m;
        for (var i = 0; i < 100; i++)
        {
            total += DecimalToCentsConverter.FromMinorUnits(1);
        }

        Assert.Equal(1.00m, total);
        Assert.Equal(100L, DecimalToCentsConverter.ToMinorUnits(total));
    }
}
