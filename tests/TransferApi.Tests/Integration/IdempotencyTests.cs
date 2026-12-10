using System.Net;
using Microsoft.EntityFrameworkCore;
using TransferApi.Tests.Support;

namespace TransferApi.Tests.Integration;

/// <summary>
/// The <c>X-Idempotency-Key</c> contract: a client that cannot tell whether its request arrived
/// must be able to retry without risking a second debit.
/// </summary>
public sealed class IdempotencyTests : IntegrationTestBase
{
    [Fact]
    public async Task Replaying_a_key_returns_the_original_transaction_and_debits_once()
    {
        var body = TransferBody(amount: 750.00m);

        var first = await PostTransferAsync(body, "idem-key-1");
        var second = await PostTransferAsync(body, "idem-key-1");

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);

        // 200, not 201: the second call created nothing.
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.Equal("true", second.Headers.GetValues("X-Idempotency-Replayed").Single());

        var original = await ReadTransferAsync(first);
        var replayed = await ReadTransferAsync(second);

        Assert.Equal(original.TransactionId, replayed.TransactionId);
        Assert.Equal(original.Timestamp, replayed.Timestamp);
        Assert.Equal(original.FromAccountBalance, replayed.FromAccountBalance);

        // The whole point: one debit, not two.
        Assert.Equal(4_250.00m, await App.BalanceOfAsync("ACC-001"));

        var count = await App.QueryAsync(context => context.Transactions.CountAsync());
        Assert.Equal(1, count);
    }

    [Fact]
    public async Task Replay_is_recognised_regardless_of_how_the_amount_was_written()
    {
        // 100 and 100.00 are the same amount of money, so they are the same request.
        var first = await PostTransferAsync(TransferBody(amount: 100m), "idem-key-2");
        var second = await PostTransferAsync(TransferBody(amount: 100.00m), "idem-key-2");

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.Equal(4_900.00m, await App.BalanceOfAsync("ACC-001"));
    }

    [Fact]
    public async Task Reusing_a_key_for_a_different_amount_is_a_conflict()
    {
        await PostTransferAsync(TransferBody(amount: 100.00m), "idem-key-3");

        var response = await PostTransferAsync(TransferBody(amount: 900.00m), "idem-key-3");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);

        var error = await ReadErrorAsync(response);
        Assert.Equal("IDEMPOTENCY_KEY_CONFLICT", error.Code);

        // Neither the original nor the conflicting amount is applied twice.
        Assert.Equal(4_900.00m, await App.BalanceOfAsync("ACC-001"));
    }

    [Fact]
    public async Task Reusing_a_key_for_a_different_destination_is_a_conflict()
    {
        await PostTransferAsync(TransferBody("ACC-001", "ACC-002"), "idem-key-4");

        var response = await PostTransferAsync(TransferBody("ACC-001", "ACC-003"), "idem-key-4");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(3_000.00m + 100.00m, await App.BalanceOfAsync("ACC-002"));
        Assert.Equal(10_000.00m, await App.BalanceOfAsync("ACC-003"));
    }

    [Fact]
    public async Task Different_keys_perform_separate_transfers()
    {
        var body = TransferBody(amount: 100.00m);

        await PostTransferAsync(body, "idem-key-5a");
        await PostTransferAsync(body, "idem-key-5b");

        Assert.Equal(4_800.00m, await App.BalanceOfAsync("ACC-001"));
    }

    [Fact]
    public async Task A_rejected_transfer_does_not_consume_its_key()
    {
        // The client asked for more than the balance, so nothing moved. The key is still free,
        // which lets the client correct the request and retry with the same one.
        var rejected = await PostTransferAsync(TransferBody(amount: 99_999.00m), "idem-key-6");
        Assert.Equal(HttpStatusCode.UnprocessableEntity, rejected.StatusCode);

        var corrected = await PostTransferAsync(TransferBody(amount: 10.00m), "idem-key-6");

        await AssertStatusAsync(corrected, HttpStatusCode.Created);
        Assert.Equal(4_990.00m, await App.BalanceOfAsync("ACC-001"));
    }

    [Fact]
    public async Task Omitting_the_key_leaves_repeat_requests_as_separate_transfers()
    {
        // Without a key there is nothing to deduplicate on, and the API must not silently guess
        // that two identical requests were a mistake.
        var body = TransferBody(amount: 100.00m);

        await PostTransferAsync(body);
        await PostTransferAsync(body);

        Assert.Equal(4_800.00m, await App.BalanceOfAsync("ACC-001"));
    }

    [Fact]
    public async Task A_blank_key_header_is_treated_as_no_key()
    {
        var body = TransferBody(amount: 100.00m);

        await PostTransferAsync(body, "   ");
        var second = await PostTransferAsync(body, "   ");

        // Both go through: whitespace is not an identity, and treating it as one would make every
        // client that sends an empty header collide with every other.
        Assert.Equal(HttpStatusCode.Created, second.StatusCode);
        Assert.Equal(4_800.00m, await App.BalanceOfAsync("ACC-001"));
    }

    [Fact]
    public async Task A_key_of_200_characters_is_accepted()
    {
        var response = await PostTransferAsync(TransferBody(amount: 100.00m), new string('k', 200));

        await AssertStatusAsync(response, HttpStatusCode.Created);
    }

    [Fact]
    public async Task A_key_longer_than_200_characters_is_a_validation_error()
    {
        var response = await PostTransferAsync(TransferBody(amount: 100.00m), new string('k', 201));

        await AssertStatusAsync(response, HttpStatusCode.BadRequest);
        Assert.Equal("VALIDATION_ERROR", (await ReadErrorAsync(response)).Code);
        Assert.Equal(5_000.00m, await App.BalanceOfAsync("ACC-001"));
    }
}
