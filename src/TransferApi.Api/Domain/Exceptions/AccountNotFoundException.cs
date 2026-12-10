using System.Net;

namespace TransferApi.Api.Domain.Exceptions;

public sealed class AccountNotFoundException(string accountId)
    : TransferApiException($"Account {accountId} was not found.")
{
    public string AccountId { get; } = accountId;

    public override string ErrorCode => "ACCOUNT_NOT_FOUND";

    public override HttpStatusCode StatusCode => HttpStatusCode.NotFound;
}
