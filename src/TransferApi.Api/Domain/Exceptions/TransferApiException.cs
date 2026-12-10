using System.Net;

namespace TransferApi.Api.Domain.Exceptions;

/// <summary>
/// Base type for every expected (i.e. non-bug) failure the API can report.
/// <para>
/// Each subclass carries its own stable <see cref="ErrorCode"/> and <see cref="StatusCode"/>, so the
/// global exception handler stays a dumb translator and no <c>switch</c> over exception types has to
/// be kept in sync as rules are added.
/// </para>
/// </summary>
public abstract class TransferApiException : Exception
{
    protected TransferApiException(string message, Exception? innerException = null)
        : base(message, innerException)
    {
    }

    /// <summary>Stable, machine-readable code clients can branch on (e.g. <c>INSUFFICIENT_FUNDS</c>).</summary>
    public abstract string ErrorCode { get; }

    /// <summary>HTTP status this failure maps to.</summary>
    public abstract HttpStatusCode StatusCode { get; }
}
