using System.ComponentModel.DataAnnotations;
using TransferApi.Api.Contracts;

namespace TransferApi.Tests.Unit;

/// <summary>
/// The request fingerprint decides whether a repeated idempotency key is an honest retry or a
/// key being reused for different money, so it has to be exact in both directions.
/// </summary>
public sealed class TransferRequestTests
{
    private static TransferRequest Request(
        string from = "ACC-001",
        string to = "ACC-002",
        decimal amount = 100.00m,
        string currency = "USD",
        string? description = "Payment") =>
        new()
        {
            FromAccountId = from,
            ToAccountId = to,
            Amount = amount,
            Currency = currency,
            Description = description
        };

    [Fact]
    public void The_same_request_fingerprints_the_same_way()
    {
        Assert.Equal(Request().ComputeFingerprint(), Request().ComputeFingerprint());
    }

    [Fact]
    public void Equivalent_amounts_written_differently_fingerprint_alike()
    {
        // A client that sends 100 and then retries with 100.00 has not changed its request.
        Assert.Equal(
            Request(amount: 100m).ComputeFingerprint(),
            Request(amount: 100.00m).ComputeFingerprint());
    }

    [Theory]
    [InlineData("ACC-009", "ACC-002", 100.00, "USD", "Payment")]
    [InlineData("ACC-001", "ACC-009", 100.00, "USD", "Payment")]
    [InlineData("ACC-001", "ACC-002", 100.01, "USD", "Payment")]
    [InlineData("ACC-001", "ACC-002", 100.00, "EUR", "Payment")]
    [InlineData("ACC-001", "ACC-002", 100.00, "USD", "Different")]
    public void Any_change_to_the_request_changes_the_fingerprint(
        string from,
        string to,
        decimal amount,
        string currency,
        string description)
    {
        Assert.NotEqual(
            Request().ComputeFingerprint(),
            Request(from, to, amount, currency, description).ComputeFingerprint());
    }

    [Fact]
    public void A_missing_description_is_distinguishable_from_an_empty_one()
    {
        Assert.NotEqual(
            Request(description: null).ComputeFingerprint(),
            Request(description: "").ComputeFingerprint());
    }

    [Fact]
    public void A_value_cannot_be_moved_between_fields_to_forge_a_fingerprint()
    {
        Assert.NotEqual(
            Request(from: "ACC-001", to: "ACC-002").ComputeFingerprint(),
            Request(from: "ACC-001|ACC-002", to: "").ComputeFingerprint());
    }

    [Fact]
    public void Transferring_to_the_same_account_fails_validation()
    {
        var request = Request(from: "ACC-001", to: "ACC-001");

        var results = request.Validate(new ValidationContext(request)).ToList();

        var result = Assert.Single(results);
        Assert.Contains("different accounts", result.ErrorMessage);
        Assert.Contains(nameof(TransferRequest.FromAccountId), result.MemberNames);
        Assert.Contains(nameof(TransferRequest.ToAccountId), result.MemberNames);
    }

    [Fact]
    public void A_transfer_between_different_accounts_passes_the_cross_field_rule()
    {
        var request = Request();

        Assert.Empty(request.Validate(new ValidationContext(request)));
    }
}
