using System.Net;

namespace TransferApi.Api.Domain.Exceptions;

/// <summary>
/// Raised when the request currency and the two account currencies do not all agree.
/// This API does no FX conversion, so a mismatch is a rejection rather than a rate lookup.
/// </summary>
public sealed class CurrencyMismatchException(string message, string? accountId = null)
    : TransferApiException(message)
{
    public string? AccountId { get; } = accountId;

    public override string ErrorCode => "CURRENCY_MISMATCH";

    public override HttpStatusCode StatusCode => HttpStatusCode.UnprocessableEntity;

    public static CurrencyMismatchException ForAccount(string accountId, string accountCurrency, string requestedCurrency) =>
        new($"Account {accountId} is denominated in {accountCurrency}, but the transfer requested {requestedCurrency}. " +
            "Currency conversion is not supported.",
            accountId);

    public static CurrencyMismatchException BetweenAccounts(
        string fromAccountId,
        string fromCurrency,
        string toAccountId,
        string toCurrency) =>
        new($"Cannot transfer between accounts of different currencies: {fromAccountId} is {fromCurrency} " +
            $"and {toAccountId} is {toCurrency}. Currency conversion is not supported.");
}
