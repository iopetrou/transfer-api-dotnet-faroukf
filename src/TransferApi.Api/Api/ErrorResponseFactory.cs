using System.Diagnostics;
using System.Net;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using TransferApi.Api.Contracts;
using TransferApi.Api.Domain.Exceptions;

namespace TransferApi.Api.Api;

/// <summary>
/// Builds <see cref="ErrorResponse"/> instances. Shared by the global exception handler and the
/// model-validation hook so that a 400 from validation and a 422 from a business rule are the same
/// shape — a client should not need two error parsers for one endpoint.
/// </summary>
public static class ErrorResponseFactory
{
    /// <summary>Message used in place of anything the framework generated from an exception.</summary>
    private const string UnusableValueMessage = "The supplied value is not valid for this field.";

    /// <summary>Field name reported when the request body could not be parsed at all.</summary>
    private const string WholeBodyField = "body";

    public static ErrorResponse FromException(HttpContext context, TransferApiException exception, DateTime timestamp) =>
        Build(
            context,
            timestamp,
            (int)exception.StatusCode,
            exception.ErrorCode,
            exception.Message);

    /// <summary>
    /// Generic 500 body. Deliberately says nothing about the underlying exception: the details are
    /// in the logs under the same <see cref="ErrorResponse.TraceId"/>, and an error body is the
    /// wrong place to publish stack traces or connection strings.
    /// </summary>
    public static ErrorResponse Unexpected(HttpContext context, DateTime timestamp) =>
        Build(
            context,
            timestamp,
            StatusCodes.Status500InternalServerError,
            "INTERNAL_ERROR",
            "An unexpected error occurred while processing the request. " +
            "Quote the traceId when reporting this.");

    public static ErrorResponse FromModelState(HttpContext context, ModelStateDictionary modelState, DateTime timestamp)
    {
        // Grouped rather than keyed directly: two ModelState entries can normalise to the same
        // field name (a JSON binding failure on "$.amount" alongside a rule on "Amount"), and
        // building a dictionary from those would throw while already handling an error.
        var details = modelState
            .Where(entry => entry.Value?.Errors.Count > 0)
            .GroupBy(entry => FieldName(entry.Key), StringComparer.Ordinal)
            .ToDictionary(
                group => group.Key,
                group => group
                    .SelectMany(entry => entry.Value!.Errors.Select(error => MessageFor(entry.Key, error)))
                    .Distinct(StringComparer.Ordinal)
                    .ToArray(),
                StringComparer.Ordinal);

        return Build(
            context,
            timestamp,
            StatusCodes.Status400BadRequest,
            "VALIDATION_ERROR",
            "The request body failed validation. See the details field for the offending fields.",
            details);
    }

    /// <summary>
    /// Picks a message a client can act on.
    /// <para>
    /// The messages written by this API's validation attributes are the ones worth showing. The
    /// deserializer's are not: it reports things like "could not be converted to
    /// System.Nullable`1[System.Decimal]", which names internal CLR types, tells the caller nothing
    /// about their JSON, and is exactly the kind of implementation detail an error body should not
    /// publish. Those entries are recognisable by their JSON-path key.
    /// </para>
    /// </summary>
    private static string MessageFor(string modelStateKey, ModelError error) =>
        IsDeserializationFailure(modelStateKey) || string.IsNullOrWhiteSpace(error.ErrorMessage)
            ? UnusableValueMessage
            : error.ErrorMessage;

    /// <summary>
    /// Turns a ModelState key into the JSON field name the client sent: <c>Amount</c> and
    /// <c>$.amount</c> both become <c>amount</c>, and a whole-body failure (key <c>$</c>) becomes
    /// <c>body</c>.
    /// </summary>
    private static string FieldName(string modelStateKey)
    {
        if (modelStateKey.Length == 0)
        {
            return WholeBodyField;
        }

        if (IsDeserializationFailure(modelStateKey))
        {
            var path = modelStateKey.TrimStart('$', '.');
            return path.Length == 0 ? WholeBodyField : ToCamelCase(path);
        }

        return ToCamelCase(modelStateKey);
    }

    /// <summary>
    /// Keys produced by the JSON input formatter are JSON paths and start with <c>$</c>, which no
    /// CLR property name can.
    /// </summary>
    private static bool IsDeserializationFailure(string modelStateKey) => modelStateKey.StartsWith('$');

    private static ErrorResponse Build(
        HttpContext context,
        DateTime timestamp,
        int status,
        string code,
        string message,
        IReadOnlyDictionary<string, string[]>? details = null) =>
        new()
        {
            Timestamp = timestamp,
            Status = status,
            Error = ReasonPhrase(status),
            Code = code,
            Message = message,
            Path = context.Request.Path.Value,
            TraceId = Activity.Current?.Id ?? context.TraceIdentifier,
            Details = details
        };

    private static string ReasonPhrase(int status) =>
        // Enum names are PascalCase ("UnprocessableEntity"); the HTTP reason phrase has spaces.
        SplitPascalCase(((HttpStatusCode)status).ToString());

    private static string SplitPascalCase(string value)
    {
        var builder = new System.Text.StringBuilder(value.Length + 4);
        for (var i = 0; i < value.Length; i++)
        {
            if (i > 0 && char.IsUpper(value[i]))
            {
                builder.Append(' ');
            }

            builder.Append(value[i]);
        }

        return builder.ToString();
    }

    /// <summary>
    /// ModelState keys use the CLR property name (<c>FromAccountId</c>); responses are camelCase,
    /// so the field names in <see cref="ErrorResponse.Details"/> match the JSON the client sent.
    /// </summary>
    private static string ToCamelCase(string key)
    {
        if (key.Length == 0 || char.IsLower(key[0]))
        {
            return key;
        }

        return char.ToLowerInvariant(key[0]) + key[1..];
    }
}
