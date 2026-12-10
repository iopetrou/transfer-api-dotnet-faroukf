using System.Net;
using TransferApi.Api.Domain;

namespace TransferApi.Api.Domain.Exceptions;

public sealed class AccountNotActiveException(string accountId, AccountStatus status)
    : TransferApiException(
        $"Account {accountId} is {status.ToString().ToUpperInvariant()} and cannot take part in a transfer.")
{
    public string AccountId { get; } = accountId;

    public AccountStatus Status { get; } = status;

    public override string ErrorCode => "ACCOUNT_NOT_ACTIVE";

    public override HttpStatusCode StatusCode => HttpStatusCode.UnprocessableEntity;
}
