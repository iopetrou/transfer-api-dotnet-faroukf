using System.Globalization;
using System.Net;

namespace TransferApi.Api.Domain.Exceptions;

public sealed class InsufficientFundsException(
    string accountId,
    decimal availableBalance,
    decimal requestedAmount,
    string currency)
    : TransferApiException(
        string.Format(
            CultureInfo.InvariantCulture,
            "Account {0} has insufficient funds: available {1:F2} {3}, requested {2:F2} {3}.",
            accountId,
            availableBalance,
            requestedAmount,
            currency))
{
    public string AccountId { get; } = accountId;

    public decimal AvailableBalance { get; } = availableBalance;

    public decimal RequestedAmount { get; } = requestedAmount;

    public override string ErrorCode => "INSUFFICIENT_FUNDS";

    /// <summary>
    /// 422 rather than 400: the request is well-formed and understood, it just cannot be
    /// satisfied against current state.
    /// </summary>
    public override HttpStatusCode StatusCode => HttpStatusCode.UnprocessableEntity;
}
