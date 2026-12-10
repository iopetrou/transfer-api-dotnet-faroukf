namespace TransferApi.Api.Contracts;

/// <summary>
/// The single error shape every non-2xx response uses — thrown business failures, model-validation
/// rejections and unhandled bugs alike. One shape means clients need one parser and one
/// <see cref="Code"/> lookup table.
/// </summary>
/// <remarks>
/// A pure data contract: <c>ErrorResponseFactory</c> (provided) populates every member, so there is
/// no behaviour left to implement here. See the README, section "Failure — one shape for every non-2xx".
/// </remarks>
public sealed record ErrorResponse
{
    /// <summary>When the error was produced (UTC).</summary>
    public required DateTime Timestamp { get; init; }

    /// <summary>HTTP status code, repeated in the body so captured payloads stay self-describing.</summary>
    public required int Status { get; init; }

    /// <summary>Reason phrase for <see cref="Status"/>, e.g. <c>Unprocessable Entity</c>.</summary>
    public required string Error { get; init; }

    /// <summary>Stable machine-readable code, e.g. <c>INSUFFICIENT_FUNDS</c>.</summary>
    public required string Code { get; init; }

    /// <summary>Human-readable explanation. Never contains a stack trace or connection detail.</summary>
    public required string Message { get; init; }

    /// <summary>Request path that produced the error.</summary>
    public string? Path { get; init; }

    /// <summary>Correlation id, so a caller's bug report can be tied back to server logs.</summary>
    public string? TraceId { get; init; }

    /// <summary>Field-level messages, present on validation failures. Keys are camelCase field names.</summary>
    public IReadOnlyDictionary<string, string[]>? Details { get; init; }
}
