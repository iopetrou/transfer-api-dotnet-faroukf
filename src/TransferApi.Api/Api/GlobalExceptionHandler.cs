using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using TransferApi.Api.Domain.Exceptions;

namespace TransferApi.Api.Api;

/// <summary>
/// One place where every unhandled exception becomes an HTTP response.
/// <para>
/// Code below it throws the exception that describes what went wrong, and the status/shape
/// decision lives here. Because each <see cref="TransferApiException"/> carries its own status and
/// code, this handler does not need a type switch that would have to be updated every time a rule
/// is added.
/// </para>
/// </summary>
public sealed class GlobalExceptionHandler(
    TimeProvider timeProvider,
    IOptions<JsonOptions> jsonOptions,
    ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        // A cancelled request has no client left to answer, and logging it as a server error would
        // be noise that hides real faults.
        if (exception is OperationCanceledException && httpContext.RequestAborted.IsCancellationRequested)
        {
            return true;
        }

        var timestamp = timeProvider.GetUtcNow().UtcDateTime;

        var response = exception switch
        {
            TransferApiException expected => HandleExpected(httpContext, expected, timestamp),
            _ => HandleUnexpected(httpContext, exception, timestamp)
        };

        httpContext.Response.StatusCode = response.Status;
        httpContext.Response.ContentType = "application/json";

        await httpContext.Response.WriteAsJsonAsync(
            response,
            jsonOptions.Value.JsonSerializerOptions,
            cancellationToken: cancellationToken);

        return true;
    }

    private Contracts.ErrorResponse HandleExpected(
        HttpContext httpContext,
        TransferApiException exception,
        DateTime timestamp)
    {
        // Expected failures are information about the request, not faults in the server, so they
        // are logged at Warning without a stack trace.
        logger.LogWarning(
            "{Method} {Path} rejected with {ErrorCode}: {Message}",
            httpContext.Request.Method,
            httpContext.Request.Path,
            exception.ErrorCode,
            exception.Message);

        return ErrorResponseFactory.FromException(httpContext, exception, timestamp);
    }

    private Contracts.ErrorResponse HandleUnexpected(HttpContext httpContext, Exception exception, DateTime timestamp)
    {
        logger.LogError(
            exception,
            "Unhandled exception while processing {Method} {Path}.",
            httpContext.Request.Method,
            httpContext.Request.Path);

        return ErrorResponseFactory.Unexpected(httpContext, timestamp);
    }
}
