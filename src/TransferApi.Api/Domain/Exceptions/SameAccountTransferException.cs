using System.Net;

namespace TransferApi.Api.Domain.Exceptions;

public sealed class SameAccountTransferException(string accountId)
    : TransferApiException($"Source and destination accounts must differ, but both are {accountId}.")
{
    public string AccountId { get; } = accountId;

    public override string ErrorCode => "SAME_ACCOUNT_TRANSFER";

    public override HttpStatusCode StatusCode => HttpStatusCode.UnprocessableEntity;
}
