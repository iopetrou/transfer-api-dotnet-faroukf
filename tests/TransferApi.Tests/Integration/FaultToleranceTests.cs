using System.Net;
using Microsoft.EntityFrameworkCore;
using TransferApi.Api.Domain;
using TransferApi.Tests.Support;

namespace TransferApi.Tests.Integration;

/// <summary>
/// Failures the real database cannot be made to produce on demand, injected at <c>SaveChanges</c>
/// by <see cref="FaultInjector"/>.
/// </summary>
public sealed class FaultToleranceTests : IntegrationTestBase
{
    /// <summary>Long enough for any sensible retry policy; short enough to catch an unbounded one.</summary>
    private static readonly TimeSpan AnswerWithin = TimeSpan.FromSeconds(30);

    [Fact]
    public async Task A_transfer_that_loses_one_concurrency_race_is_retried_and_completes()
    {
        App.Faults.FailBalanceUpdates(times: 1);

        var response = await PostTransferAsync(TransferBody(amount: 100.00m));

        await AssertStatusAsync(response, HttpStatusCode.Created);
        Assert.Equal(1, App.Faults.Injected);

        // Moved once, not once per attempt.
        Assert.Equal(4_900.00m, await App.BalanceOfAsync("ACC-001"));
        Assert.Equal(3_100.00m, await App.BalanceOfAsync("ACC-002"));

        var completed = await App.QueryAsync(context => context.Transactions
            .AsNoTracking()
            .CountAsync(t => t.Status == TransferStatus.Completed));
        Assert.Equal(1, completed);
    }

    [Fact]
    public async Task Contention_that_never_clears_ends_in_a_conflict_not_a_hang()
    {
        App.Faults.FailBalanceUpdates();

        using var timeout = new CancellationTokenSource(AnswerWithin);
        HttpResponseMessage response;
        try
        {
            response = await PostTransferAsync(TransferBody(amount: 100.00m), "contended-key", timeout.Token);
        }
        catch (OperationCanceledException)
        {
            Assert.Fail($"No answer within {AnswerWithin.TotalSeconds}s: the retry loop is not bounded.");
            return;
        }

        await AssertStatusAsync(response, HttpStatusCode.Conflict);
        Assert.Equal("CONCURRENT_MODIFICATION", (await ReadErrorAsync(response)).Code);

        // It did retry before giving up.
        Assert.True(App.Faults.Injected > 1, $"Expected more than one attempt, saw {App.Faults.Injected}.");

        Assert.Equal(5_000.00m, await App.BalanceOfAsync("ACC-001"));
        Assert.Equal(3_000.00m, await App.BalanceOfAsync("ACC-002"));

        // Nothing committed, so the key is still free: once the contention clears, the client's
        // retry with the same key goes through.
        App.Faults.Reset();
        var retry = await PostTransferAsync(TransferBody(amount: 100.00m), "contended-key");

        await AssertStatusAsync(retry, HttpStatusCode.Created);
        Assert.Equal(4_900.00m, await App.BalanceOfAsync("ACC-001"));
    }

    [Fact]
    public async Task A_failed_audit_write_does_not_hide_the_business_error()
    {
        App.Faults.FailAuditWrites();

        var response = await PostTransferAsync(TransferBody(amount: 9_999.00m));

        await AssertStatusAsync(response, HttpStatusCode.UnprocessableEntity);
        Assert.Equal("INSUFFICIENT_FUNDS", (await ReadErrorAsync(response)).Code);

        // The audit row was attempted, and its failure was absorbed.
        Assert.True(App.Faults.Injected >= 1, "The rejected transfer never tried to write its audit row.");

        Assert.Equal(5_000.00m, await App.BalanceOfAsync("ACC-001"));
        Assert.Equal(3_000.00m, await App.BalanceOfAsync("ACC-002"));
    }
}
