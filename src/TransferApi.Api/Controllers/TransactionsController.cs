using Microsoft.AspNetCore.Mvc;
using TransferApi.Api.Contracts;
using TransferApi.Api.Services;

namespace TransferApi.Api.Controllers;

/// <summary>Money transfers between accounts.</summary>
/// <remarks>
/// TODO(candidate): both actions are declared but neither is routed or implemented. You need to
/// <list type="number">
///   <item>attribute-route each action (verb + template) and bind its parameters,</item>
///   <item>declare the response types so Swagger documents the contract,</item>
///   <item>return the right status code, headers and body for each outcome.</item>
/// </list>
/// See the README, section "3. TransactionsController".
/// </remarks>
[ApiController]
[Route("api/v1/transactions")]
[Produces("application/json")]
public sealed class TransactionsController(ITransferService transferService) : ControllerBase
{
    /// <summary>Header clients use to make a transfer safely retryable.</summary>
    public const string IdempotencyKeyHeader = "X-Idempotency-Key";

    /// <summary>Set on a response that replayed an earlier transfer instead of creating one.</summary>
    public const string IdempotencyReplayedHeader = "X-Idempotency-Replayed";

    /// <summary>Transfers money between two accounts.</summary>
    /// <param name="request">The transfer to perform.</param>
    /// <param name="idempotencyKey">Value of the <c>X-Idempotency-Key</c> header, if the client sent one.</param>
    /// <param name="cancellationToken">Cancelled when the client disconnects.</param>
    /// <remarks>
    /// TODO(candidate): route it as <c>POST transfer</c>, bind the body and the idempotency header,
    /// and translate the service's <see cref="TransferOutcome"/> into a response:
    /// <list type="bullet">
    ///   <item>a new transfer is a 201 whose <c>Location</c> points at the GET action,</item>
    ///   <item>a replay is a 200 carrying <c>X-Idempotency-Replayed: true</c>,</item>
    ///   <item>a whitespace-only key is not an identity — treat it as absent.</item>
    /// </list>
    /// </remarks>
    public Task<ActionResult<TransferResponse>> Transfer(
        TransferRequest request,
        string? idempotencyKey,
        CancellationToken cancellationToken) =>
        throw new NotImplementedException(
            "TODO(candidate): call the service and map its outcome onto 201/200 with the right headers.");

    /// <summary>Reads a single transaction, completed or failed.</summary>
    /// <param name="transactionId">Id returned by the transfer endpoint, e.g. <c>TXN-9f8e...</c>.</param>
    /// <param name="cancellationToken">Cancelled when the client disconnects.</param>
    /// <remarks>
    /// TODO(candidate): route it as <c>GET {transactionId}</c> and return the transaction. An
    /// unknown id is the service's business to reject, not this method's.
    /// </remarks>
    public Task<ActionResult<TransferResponse>> GetTransaction(
        string transactionId,
        CancellationToken cancellationToken) =>
        throw new NotImplementedException("TODO(candidate): read the transaction and return it.");
}
