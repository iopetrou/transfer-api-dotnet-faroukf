using System.Text.Json;

namespace TransferApi.Api.Contracts;

/// <summary>
/// Renders enum members in upper case — <c>COMPLETED</c>, <c>ACTIVE</c> — so the JSON matches both
/// the values stored in the <c>status</c> columns and the contract clients are given. Without it,
/// <see cref="System.Text.Json.Serialization.JsonStringEnumConverter"/> would emit the C# member
/// name (<c>Completed</c>), making the wire format an accident of naming convention.
/// </summary>
public sealed class UpperCaseJsonNamingPolicy : JsonNamingPolicy
{
    public static readonly UpperCaseJsonNamingPolicy Instance = new();

    public override string ConvertName(string name) => name.ToUpperInvariant();
}
