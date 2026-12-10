using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace TransferApi.Api.Infrastructure.Persistence;

/// <summary>
/// Keeps <see cref="DateTime"/> values UTC across a round trip.
/// <para>
/// SQLite stores timestamps as text with no time-zone information, so EF materialises them with
/// <see cref="DateTimeKind.Unspecified"/>. Any later <c>ToLocalTime</c>/<c>ToUniversalTime</c> then
/// shifts the value by the server's offset — a class of bug that only shows up outside UTC.
/// This converter writes UTC and stamps the kind back on read.
/// </para>
/// </summary>
public sealed class UtcDateTimeConverter : ValueConverter<DateTime, DateTime>
{
    public UtcDateTimeConverter()
        : base(
            value => value.Kind == DateTimeKind.Utc ? value : value.ToUniversalTime(),
            value => DateTime.SpecifyKind(value, DateTimeKind.Utc))
    {
    }
}

/// <summary>
/// Stores an enum as its upper-case name: rows stay readable in a SQL console and the mapping
/// survives members being reordered, unlike ordinal storage.
/// </summary>
public sealed class UpperCaseEnumConverter<TEnum> : ValueConverter<TEnum, string>
    where TEnum : struct, Enum
{
    public UpperCaseEnumConverter()
        : base(
            value => value.ToString().ToUpperInvariant(),
            text => Enum.Parse<TEnum>(text, true))
    {
    }
}
