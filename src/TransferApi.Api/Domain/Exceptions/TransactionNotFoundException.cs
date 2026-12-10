using System.Net;

namespace TransferApi.Api.Domain.Exceptions;

public sealed class TransactionNotFoundException(string transactionId)
    : TransferApiException($"Transaction {transactionId} was not found.")
{
    public string TransactionId { get; } = transactionId;

    public override string ErrorCode => "TRANSACTION_NOT_FOUND";

    public override HttpStatusCode StatusCode => HttpStatusCode.NotFound;
}
