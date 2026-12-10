using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using TransferApi.Api.Contracts;

namespace TransferApi.Tests.Support;

/// <summary>
/// Gives every test its own application instance and database file.
/// <para>
/// xUnit constructs a new test-class instance per test, so building the factory here means no test
/// can observe balances another test moved. Sharing one seeded database would make assertions
/// depend on execution order, which is how concurrency suites turn flaky.
/// </para>
/// </summary>
public abstract class IntegrationTestBase : IAsyncLifetime
{
    protected const string TransferUrl = "/api/v1/transactions/transfer";

    protected static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private TransferApiFactory factory = null!;

    protected HttpClient Client { get; private set; } = null!;

    protected TransferApiFactory App => factory;

    public Task InitializeAsync()
    {
        factory = new TransferApiFactory();

        // Creating the client is what starts the host, which seeds the six test accounts.
        Client = factory.CreateClient();
        return Task.CompletedTask;
    }

    public Task DisposeAsync()
    {
        Client.Dispose();
        factory.Dispose();
        return Task.CompletedTask;
    }

    protected Task<HttpResponseMessage> PostTransferAsync(
        object body,
        string? idempotencyKey = null,
        CancellationToken cancellationToken = default)
    {
        var message = new HttpRequestMessage(HttpMethod.Post, TransferUrl)
        {
            Content = JsonContent.Create(body, options: Json)
        };

        if (idempotencyKey is not null)
        {
            message.Headers.Add("X-Idempotency-Key", idempotencyKey);
        }

        return Client.SendAsync(message, cancellationToken);
    }

    /// <summary>Posts a body that is not valid JSON, to exercise the malformed-request path.</summary>
    protected Task<HttpResponseMessage> PostRawAsync(string body)
    {
        var content = new StringContent(body, Encoding.UTF8);
        content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
        return Client.PostAsync(TransferUrl, content);
    }

    /// <summary>
    /// Asserts the status code and, when it does not match, reports the response body. A bare
    /// status comparison tells you a request failed but not why, which turns any surprise into a
    /// second debugging round trip.
    /// </summary>
    protected static async Task AssertStatusAsync(HttpResponseMessage response, HttpStatusCode expected)
    {
        if (response.StatusCode == expected)
        {
            return;
        }

        var body = await response.Content.ReadAsStringAsync();
        Assert.Fail(
            $"Expected {(int)expected} {expected} but got {(int)response.StatusCode} {response.StatusCode}. " +
            $"Body: {body}");
    }

    protected static async Task<TransferResponse> ReadTransferAsync(HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<TransferResponse>(Json)
        ?? throw new InvalidOperationException("Expected a transfer payload, got an empty body.");

    protected static async Task<ErrorResponse> ReadErrorAsync(HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<ErrorResponse>(Json)
        ?? throw new InvalidOperationException("Expected an error payload, got an empty body.");

    /// <summary>A valid request body, with individual fields overridable per test.</summary>
    protected static Dictionary<string, object?> TransferBody(
        string from = "ACC-001",
        string to = "ACC-002",
        object? amount = null,
        string? currency = "USD",
        string? description = "Test transfer") =>
        new()
        {
            ["fromAccountId"] = from,
            ["toAccountId"] = to,
            ["amount"] = amount ?? 100.00m,
            ["currency"] = currency,
            ["description"] = description
        };
}
