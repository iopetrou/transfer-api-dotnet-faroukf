using Microsoft.EntityFrameworkCore;
using System.Net;
using System.Text.Json;
using TransferApi.Tests.Support;

namespace TransferApi.Tests.Integration;

/// <summary>
/// Pins the JSON on the wire. These read the raw response text rather than a deserialised object
/// on purpose: a typed assertion would pass even if the casing, the field names or the decimal
/// scale changed, and those are the parts a client actually depends on.
/// </summary>
public sealed class WireFormatTests : IntegrationTestBase
{
    [Fact]
    public async Task Transfer_response_uses_camelCase_fields_and_upper_case_status()
    {
        var response = await PostTransferAsync(TransferBody(amount: 100.00m));
        await AssertStatusAsync(response, HttpStatusCode.Created);

        var payload = await response.Content.ReadAsStringAsync();

        using var document = JsonDocument.Parse(payload);
        var root = document.RootElement;

        Assert.Equal("COMPLETED", root.GetProperty("status").GetString());
        Assert.Equal("ACC-001", root.GetProperty("fromAccountId").GetString());

        // Money keeps two decimal places rather than collapsing to "4900", matching DECIMAL(19,2).
        Assert.Equal("4900.00", root.GetProperty("fromAccountBalance").GetRawText());
        Assert.Equal("100.00", root.GetProperty("amount").GetRawText());

        // Timestamps are UTC and carry the marker that says so.
        Assert.EndsWith("Z", root.GetProperty("timestamp").GetString());

        // failureReason is null on a completed transfer, and null fields are omitted rather than
        // sent as literal nulls.
        Assert.False(root.TryGetProperty("failureReason", out _));
    }

    [Fact]
    public async Task Error_responses_all_share_one_shape()
    {
        var cases = new[]
        {
            // (request, expected status, expected code)
            (PostTransferAsync(TransferBody(amount: 0m)), HttpStatusCode.BadRequest, "VALIDATION_ERROR"),
            (PostTransferAsync(TransferBody(from: "ACC-999")), HttpStatusCode.NotFound, "ACCOUNT_NOT_FOUND"),
            (PostTransferAsync(TransferBody(amount: 99_999m)), HttpStatusCode.UnprocessableEntity, "INSUFFICIENT_FUNDS")
        };

        foreach (var (request, expectedStatus, expectedCode) in cases)
        {
            var response = await request;
            Assert.Equal(expectedStatus, response.StatusCode);

            using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            var root = document.RootElement;

            // Every error, whatever produced it, carries the same five fields.
            Assert.Equal((int)expectedStatus, root.GetProperty("status").GetInt32());
            Assert.Equal(expectedCode, root.GetProperty("code").GetString());
            Assert.False(string.IsNullOrWhiteSpace(root.GetProperty("message").GetString()));
            Assert.Equal("/api/v1/transactions/transfer", root.GetProperty("path").GetString());
            Assert.EndsWith("Z", root.GetProperty("timestamp").GetString());
            Assert.False(string.IsNullOrWhiteSpace(root.GetProperty("traceId").GetString()));

            // No stack traces, no exception type names.
            Assert.DoesNotContain("   at ", await response.Content.ReadAsStringAsync());
        }
    }

    [Fact]
    public async Task A_failed_transfer_read_back_reports_its_reason()
    {
        await PostTransferAsync(TransferBody(amount: 99_999m));

        var failedId = await App.QueryAsync(async context =>
            (await context.Transactions.AsNoTracking().SingleAsync()).TransactionId);

        var response = await Client.GetAsync($"/api/v1/transactions/{failedId}");
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("FAILED", document.RootElement.GetProperty("status").GetString());
        Assert.Contains(
            "INSUFFICIENT_FUNDS",
            document.RootElement.GetProperty("failureReason").GetString());
    }
}
