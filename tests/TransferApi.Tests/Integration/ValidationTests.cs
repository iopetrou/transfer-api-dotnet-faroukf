using System.Net;
using TransferApi.Tests.Support;

namespace TransferApi.Tests.Integration;

/// <summary>
/// Everything the API should reject before any account is touched. All of these are 400s with the
/// same error envelope as a business failure, differing only in <c>code</c> and <c>details</c>.
/// </summary>
public sealed class ValidationTests : IntegrationTestBase
{
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(-0.01)]
    public async Task Amount_must_be_positive(decimal amount)
    {
        var response = await PostTransferAsync(TransferBody(amount: amount));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var error = await ReadErrorAsync(response);
        Assert.Equal("VALIDATION_ERROR", error.Code);
        Assert.NotNull(error.Details);
        Assert.True(error.Details.ContainsKey("amount"), "Expected the 'amount' field to be reported.");
    }

    [Fact]
    public async Task Amount_may_not_carry_sub_cent_precision()
    {
        // Rejected rather than rounded: 0.005 of someone's money is still someone's money.
        var response = await PostTransferAsync(TransferBody(amount: 10.005m));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var error = await ReadErrorAsync(response);
        Assert.Contains("decimal places", error.Details!["amount"].Single());
    }

    [Fact]
    public async Task Amount_is_required()
    {
        var body = TransferBody();
        body.Remove("amount");

        var response = await PostTransferAsync(body);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True((await ReadErrorAsync(response)).Details!.ContainsKey("amount"));
    }

    [Fact]
    public async Task Source_and_destination_must_differ()
    {
        var response = await PostTransferAsync(TransferBody("ACC-001", "ACC-001"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var error = await ReadErrorAsync(response);
        Assert.Equal("VALIDATION_ERROR", error.Code);
        Assert.Contains(
            "different accounts",
            string.Join(" ", error.Details!.Values.SelectMany(messages => messages)));

        Assert.Equal(5_000.00m, await App.BalanceOfAsync("ACC-001"));
    }

    [Theory]
    [InlineData("usd")]
    [InlineData("US")]
    [InlineData("USDD")]
    [InlineData("")]
    public async Task Currency_must_be_a_three_letter_uppercase_code(string currency)
    {
        var response = await PostTransferAsync(TransferBody(currency: currency));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True((await ReadErrorAsync(response)).Details!.ContainsKey("currency"));
    }

    [Fact]
    public async Task Account_ids_are_required()
    {
        var response = await PostTransferAsync(TransferBody(from: "", to: ""));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var details = (await ReadErrorAsync(response)).Details!;
        Assert.True(details.ContainsKey("fromAccountId"));
        Assert.True(details.ContainsKey("toAccountId"));
    }

    [Fact]
    public async Task Description_longer_than_the_column_is_rejected()
    {
        var response = await PostTransferAsync(TransferBody(description: new string('x', 256)));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True((await ReadErrorAsync(response)).Details!.ContainsKey("description"));
    }

    [Fact]
    public async Task Malformed_json_is_a_bad_request_not_a_server_error()
    {
        var response = await PostRawAsync("{ this is not json ");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("VALIDATION_ERROR", (await ReadErrorAsync(response)).Code);
    }

    [Fact]
    public async Task A_wrongly_typed_amount_does_not_leak_an_exception_message()
    {
        var response = await PostRawAsync(
            """
            { "fromAccountId": "ACC-001", "toAccountId": "ACC-002", "amount": "lots", "currency": "USD" }
            """);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var error = await ReadErrorAsync(response);
        Assert.Equal("VALIDATION_ERROR", error.Code);

        // Binding failures arrive with an exception attached; the response must not echo it.
        var messages = string.Join(" ", error.Details!.Values.SelectMany(m => m));
        Assert.DoesNotContain("System.", messages);
        Assert.DoesNotContain("Exception", messages);
    }
}
