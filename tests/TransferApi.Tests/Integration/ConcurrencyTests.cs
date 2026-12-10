using System.Net;
using Microsoft.EntityFrameworkCore;
using TransferApi.Api.Domain;
using TransferApi.Tests.Support;

namespace TransferApi.Tests.Integration;

/// <summary>
/// Concurrency: each test fires real overlapping HTTP requests at the real database.
/// </summary>
public sealed class ConcurrencyTests : IntegrationTestBase
{
    [Fact]
    public async Task Concurrent_transfers_never_overdraw_the_source_account()
    {
        // ACC-001 holds 5,000. Ten simultaneous requests each want 1,000, so at most five can be
        // honoured.
        const int requests = 10;
        const decimal amount = 1_000.00m;

        var responses = await Task.WhenAll(Enumerable.Range(0, requests)
            .Select(_ => PostTransferAsync(TransferBody("ACC-001", "ACC-002", amount: amount))));

        var succeeded = responses.Count(r => r.StatusCode == HttpStatusCode.Created);
        var rejected = responses.Count(r => r.StatusCode == HttpStatusCode.UnprocessableEntity);

        Assert.Equal(5, succeeded);
        Assert.Equal(requests - 5, rejected);

        Assert.Equal(0.00m, await App.BalanceOfAsync("ACC-001"));
        Assert.Equal(3_000.00m + 5 * amount, await App.BalanceOfAsync("ACC-002"));
    }

    [Fact]
    public async Task Concurrent_transfers_conserve_the_total_money_in_the_system()
    {
        var before = await App.TotalMoneyInSystemAsync();

        // A mesh of overlapping transfers in both directions between three accounts.
        var pairs = new[]
        {
            ("ACC-001", "ACC-002"), ("ACC-002", "ACC-001"),
            ("ACC-002", "ACC-003"), ("ACC-003", "ACC-002"),
            ("ACC-001", "ACC-003"), ("ACC-003", "ACC-001")
        };

        var responses = await Task.WhenAll(Enumerable.Range(0, 30)
            .Select(i => pairs[i % pairs.Length])
            .Select(pair => PostTransferAsync(TransferBody(pair.Item1, pair.Item2, amount: 100.00m))));

        Assert.All(responses, response => Assert.Equal(HttpStatusCode.Created, response.StatusCode));
        Assert.Equal(before, await App.TotalMoneyInSystemAsync());
    }

    [Fact]
    public async Task Opposing_transfers_between_the_same_two_accounts_do_not_deadlock()
    {
        // Transfers in both directions between the same two accounts, all at once.
        var responses = await Task.WhenAll(Enumerable.Range(0, 20)
            .Select(i => i % 2 == 0
                ? PostTransferAsync(TransferBody("ACC-001", "ACC-002", amount: 10.00m))
                : PostTransferAsync(TransferBody("ACC-002", "ACC-001", amount: 10.00m))));

        Assert.All(responses, response => Assert.Equal(HttpStatusCode.Created, response.StatusCode));

        // Ten each way at the same amount nets out to the starting balances.
        Assert.Equal(5_000.00m, await App.BalanceOfAsync("ACC-001"));
        Assert.Equal(3_000.00m, await App.BalanceOfAsync("ACC-002"));
    }

    [Fact]
    public async Task Concurrent_retries_of_one_idempotency_key_debit_exactly_once()
    {
        // The realistic failure mode: a client times out and its retries arrive together.
        const int retries = 8;
        var body = TransferBody("ACC-003", "ACC-002", amount: 500.00m);

        var responses = await Task.WhenAll(Enumerable.Range(0, retries)
            .Select(_ => PostTransferAsync(body, "duplicate-retry-key")));

        var created = responses.Count(r => r.StatusCode == HttpStatusCode.Created);
        var replayed = responses.Count(r => r.StatusCode == HttpStatusCode.OK);

        Assert.Equal(1, created);
        Assert.Equal(retries - 1, replayed);

        // Every response describes the same transaction.
        var transactionIds = new HashSet<string>();
        foreach (var response in responses)
        {
            transactionIds.Add((await ReadTransferAsync(response)).TransactionId);
        }

        Assert.Single(transactionIds);

        Assert.Equal(9_500.00m, await App.BalanceOfAsync("ACC-003"));
        Assert.Equal(3_500.00m, await App.BalanceOfAsync("ACC-002"));

        var committed = await App.QueryAsync(context => context.Transactions
            .AsNoTracking()
            .CountAsync(t => t.Status == TransferStatus.Completed));
        Assert.Equal(1, committed);
    }

    [Fact]
    public async Task Every_committed_transfer_leaves_exactly_one_ledger_row()
    {
        const int requests = 12;

        var responses = await Task.WhenAll(Enumerable.Range(0, requests)
            .Select(_ => PostTransferAsync(TransferBody("ACC-003", "ACC-005", amount: 100.00m))));

        Assert.All(responses, response => Assert.Equal(HttpStatusCode.Created, response.StatusCode));

        var ledger = await App.QueryAsync(context => context.Transactions.AsNoTracking().ToListAsync());

        Assert.Equal(requests, ledger.Count);
        Assert.Equal(requests, ledger.Select(t => t.TransactionId).Distinct().Count());

        // The recorded running balances must be the 12 distinct steps down from 10,000.
        var recordedSourceBalances = ledger.Select(t => t.FromAccountBalance).OrderDescending().ToList();
        var expected = Enumerable.Range(1, requests).Select(step => 10_000.00m - step * 100.00m).ToList();
        Assert.Equal(expected, recordedSourceBalances);
    }

    [Fact]
    public async Task Concurrent_reuse_of_one_key_for_different_transfers_is_a_conflict_not_an_error()
    {
        // Same key, two different bodies, all at once. Exactly one can own the key; every other
        // request must be told so with a 409, never a 500.
        const int requests = 8;

        var responses = await Task.WhenAll(Enumerable.Range(0, requests)
            .Select(i => PostTransferAsync(
                TransferBody("ACC-003", i % 2 == 0 ? "ACC-002" : "ACC-005", amount: 100.00m),
                "contested-key")));

        var statuses = responses.Select(r => (int)r.StatusCode).ToList();
        Assert.DoesNotContain(statuses, status => status >= 500);

        var created = responses.Count(r => r.StatusCode == HttpStatusCode.Created);
        var replayed = responses.Count(r => r.StatusCode == HttpStatusCode.OK);
        var conflicts = responses.Count(r => r.StatusCode == HttpStatusCode.Conflict);

        Assert.Equal(1, created);
        Assert.Equal(requests, created + replayed + conflicts);

        // One transfer of 100 left ACC-003, whichever body won.
        Assert.Equal(9_900.00m, await App.BalanceOfAsync("ACC-003"));

        var committed = await App.QueryAsync(context => context.Transactions
            .AsNoTracking()
            .CountAsync(t => t.Status == TransferStatus.Completed));
        Assert.Equal(1, committed);
    }
}
