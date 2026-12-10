using System.Net;
using Microsoft.EntityFrameworkCore;
using TransferApi.Api.Domain;
using TransferApi.Tests.Support;

namespace TransferApi.Tests.Integration;

/// <summary>The happy path and the business rules, end to end over HTTP.</summary>
public sealed class TransferEndpointTests : IntegrationTestBase
{
    [Fact]
    public async Task Transfer_moves_the_money_and_returns_the_new_balances()
    {
        var response = await PostTransferAsync(TransferBody(amount: 1_000.00m));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var transfer = await ReadTransferAsync(response);

        Assert.StartsWith("TXN-", transfer.TransactionId);
        Assert.Equal(TransferStatus.Completed, transfer.Status);
        Assert.Equal(1_000.00m, transfer.Amount);
        Assert.Equal(4_000.00m, transfer.FromAccountBalance);
        Assert.Equal(4_000.00m, transfer.ToAccountBalance);

        // The response is only a claim; the database is the fact.
        Assert.Equal(4_000.00m, await App.BalanceOfAsync("ACC-001"));
        Assert.Equal(4_000.00m, await App.BalanceOfAsync("ACC-002"));

        // Location must point at something that actually resolves.
        Assert.NotNull(response.Headers.Location);
        var followed = await Client.GetAsync(response.Headers.Location);
        Assert.Equal(HttpStatusCode.OK, followed.StatusCode);
        Assert.Equal(transfer.TransactionId, (await ReadTransferAsync(followed)).TransactionId);
    }

    [Fact]
    public async Task Transfer_creates_no_money_and_destroys_none()
    {
        var before = await App.TotalMoneyInSystemAsync();

        // ACC-006 is EUR, so it is excluded; every other pairing is USD.
        foreach (var (from, to) in new[] { ("ACC-001", "ACC-002"), ("ACC-002", "ACC-003"), ("ACC-003", "ACC-005") })
        {
            var response = await PostTransferAsync(TransferBody(from, to, amount: 250.55m));
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        }

        Assert.Equal(before, await App.TotalMoneyInSystemAsync());
    }

    [Fact]
    public async Task Transfer_of_the_entire_balance_is_allowed_and_leaves_zero()
    {
        var response = await PostTransferAsync(TransferBody("ACC-005", "ACC-001", amount: 2_000.00m));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(0.00m, await App.BalanceOfAsync("ACC-005"));
    }

    [Fact]
    public async Task Transfer_rejects_an_amount_larger_than_the_balance_and_moves_nothing()
    {
        var response = await PostTransferAsync(TransferBody("ACC-001", "ACC-002", amount: 5_000.01m));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);

        var error = await ReadErrorAsync(response);
        Assert.Equal("INSUFFICIENT_FUNDS", error.Code);
        Assert.Contains("insufficient funds", error.Message, StringComparison.OrdinalIgnoreCase);

        // The rollback is the point of the test: a partially applied transfer would show here.
        Assert.Equal(5_000.00m, await App.BalanceOfAsync("ACC-001"));
        Assert.Equal(3_000.00m, await App.BalanceOfAsync("ACC-002"));
    }

    [Fact]
    public async Task Rejected_transfer_is_still_recorded_for_audit()
    {
        await PostTransferAsync(TransferBody("ACC-001", "ACC-002", amount: 9_999.00m));

        var failed = await App.QueryAsync(context => context.Transactions
            .AsNoTracking()
            .Where(t => t.Status == TransferStatus.Failed)
            .ToListAsync());

        var record = Assert.Single(failed);
        Assert.Equal("ACC-001", record.FromAccountId);
        Assert.Equal(9_999.00m, record.Amount);
        Assert.Contains("INSUFFICIENT_FUNDS", record.FailureReason);

        // The audit row records the balances as they stood — unchanged.
        Assert.Equal(5_000.00m, record.FromAccountBalance);
        Assert.Equal(3_000.00m, record.ToAccountBalance);
    }

    [Theory]
    [InlineData("ACC-999", "ACC-001")]
    [InlineData("ACC-001", "ACC-999")]
    public async Task Transfer_reports_a_missing_account_as_not_found(string from, string to)
    {
        var response = await PostTransferAsync(TransferBody(from, to));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);

        var error = await ReadErrorAsync(response);
        Assert.Equal("ACCOUNT_NOT_FOUND", error.Code);
        Assert.Contains("ACC-999", error.Message);
    }

    [Theory]
    [InlineData("ACC-004", "ACC-001")]
    [InlineData("ACC-001", "ACC-004")]
    public async Task Transfer_refuses_a_suspended_account_on_either_side(string from, string to)
    {
        var response = await PostTransferAsync(TransferBody(from, to, amount: 50.00m));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);

        var error = await ReadErrorAsync(response);
        Assert.Equal("ACCOUNT_NOT_ACTIVE", error.Code);
        Assert.Contains("SUSPENDED", error.Message);

        Assert.Equal(500.00m, await App.BalanceOfAsync("ACC-004"));
    }

    [Fact]
    public async Task Transfer_refuses_to_convert_between_currencies()
    {
        // ACC-006 is denominated in EUR.
        var response = await PostTransferAsync(TransferBody("ACC-001", "ACC-006", amount: 100.00m));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);

        var error = await ReadErrorAsync(response);
        Assert.Equal("CURRENCY_MISMATCH", error.Code);

        Assert.Equal(5_000.00m, await App.BalanceOfAsync("ACC-001"));
        Assert.Equal(4_000.00m, await App.BalanceOfAsync("ACC-006"));
    }

    [Fact]
    public async Task Transfer_refuses_a_currency_the_source_account_does_not_hold()
    {
        // Both accounts are USD; the request claims GBP.
        var response = await PostTransferAsync(TransferBody(currency: "GBP"));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal("CURRENCY_MISMATCH", (await ReadErrorAsync(response)).Code);
    }

    [Fact]
    public async Task Get_transaction_returns_not_found_for_an_unknown_id()
    {
        var response = await Client.GetAsync("/api/v1/transactions/TXN-does-not-exist");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);

        var error = await ReadErrorAsync(response);
        Assert.Equal("TRANSACTION_NOT_FOUND", error.Code);
        Assert.Equal("/api/v1/transactions/TXN-does-not-exist", error.Path);
        Assert.NotNull(error.TraceId);
    }

    [Fact]
    public async Task Amounts_keep_full_decimal_precision_across_many_transfers()
    {
        // 0.01 repeated is where a float-backed balance drifts. 300 x 0.01 must be exactly 3.00.
        for (var i = 0; i < 300; i++)
        {
            var response = await PostTransferAsync(TransferBody("ACC-001", "ACC-002", amount: 0.01m));
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        }

        Assert.Equal(4_997.00m, await App.BalanceOfAsync("ACC-001"));
        Assert.Equal(3_003.00m, await App.BalanceOfAsync("ACC-002"));
    }
}
