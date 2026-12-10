using Microsoft.Extensions.DependencyInjection;
using TransferApi.Api.Contracts;
using TransferApi.Api.Domain.Exceptions;
using TransferApi.Api.Services;
using TransferApi.Tests.Support;

namespace TransferApi.Tests.Integration;

/// <summary>
/// The service called directly, without the HTTP layer's model validation in front of it.
/// </summary>
public sealed class TransferServiceTests : IntegrationTestBase
{
    [Fact]
    public async Task The_service_refuses_a_same_account_transfer_on_its_own()
    {
        await using var scope = App.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<ITransferService>();

        var request = new TransferRequest
        {
            FromAccountId = "ACC-001",
            ToAccountId = "ACC-001",
            Amount = 100.00m,
            Currency = "USD"
        };

        await Assert.ThrowsAsync<SameAccountTransferException>(() => service.TransferAsync(request, null));

        Assert.Equal(5_000.00m, await App.BalanceOfAsync("ACC-001"));
    }
}
