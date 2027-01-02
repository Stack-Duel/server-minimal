using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace StackDuel.IntegrationTests;

[Collection(IntegrationTestCollection.Name)]
public sealed class ApiFailureTests(PostgresFixture postgres) : IDisposable
{
    private const int RequestsPerMinute = 60;

    private readonly ApiFactory _factory = new(postgres);
    private static readonly CancellationToken Token = TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("Host=localhost;Port=1;Database=stackduel;Username=nobody;Password=nothing;Timeout=5")]
    [InlineData("Host=database.invalid;Database=stackduel;Username=nobody;Password=nothing;Timeout=5")]
    public async Task ReturnsServiceUnavailable_WhenTheDatabaseCannotBeReached(string connectionString)
    {
        await using var factory = WithDatabase(connectionString);
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/api/v1/languages", Token);
        string body = await response.Content.ReadAsStringAsync(Token);
        using var problem = JsonDocument.Parse(body);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(503, problem.RootElement.GetProperty("status").GetInt32());
        Assert.DoesNotContain("nobody", body);
    }

    [Fact]
    public async Task ReturnsTooManyRequests_OnceTheLimitIsPassed()
    {
        using var client = _factory.ClientFor("auth0|rate-limited");

        var responses = await Task.WhenAll(
            Enumerable.Range(0, (RequestsPerMinute * 2) + 1).Select(_ => client.GetAsync("/api/v1/languages", Token))
        );
        var rejected = responses.First(response => response.StatusCode == HttpStatusCode.TooManyRequests);

        Assert.Equal("application/problem+json", rejected.Content.Headers.ContentType?.MediaType);
        Assert.Equal(TimeSpan.FromSeconds(60), rejected.Headers.RetryAfter?.Delta);
    }

    [Fact]
    public async Task LimitsSignedOutVisitors_ByTheAddressTheProxyAdds()
    {
        using var client = _factory.AnonymousClient();

        var flood = await Task.WhenAll(
            Enumerable
                .Range(0, (RequestsPerMinute * 2) + 1)
                .Select(index => GetFromAsync(client, $"198.51.100.{index}, 203.0.113.7"))
        );

        Assert.Contains(HttpStatusCode.TooManyRequests, flood);
        Assert.Equal(HttpStatusCode.OK, await GetFromAsync(client, "203.0.113.8"));
    }

    private static async Task<HttpStatusCode> GetFromAsync(HttpClient client, string forwardedFor)
    {
        using HttpRequestMessage request = new(HttpMethod.Get, "/api/v1/languages");
        request.Headers.Add("X-Forwarded-For", forwardedFor);
        using var response = await client.SendAsync(request, Token);
        return response.StatusCode;
    }

    [Fact]
    public async Task DocumentsTheSharedFailures_OnEveryOperation()
    {
        using var client = _factory.AnonymousClient();

        using var document = JsonDocument.Parse(await client.GetStringAsync("/openapi/v1.json", Token));
        var operations = document
            .RootElement.GetProperty("paths")
            .EnumerateObject()
            .SelectMany(path => path.Value.EnumerateObject())
            .Select(operation => operation.Value.GetProperty("responses"));

        Assert.All(operations, responses =>
        {
            Assert.True(responses.TryGetProperty("429", out _));
            Assert.True(responses.TryGetProperty("500", out _));
            Assert.True(responses.TryGetProperty("503", out _));
        });
    }

    private WebApplicationFactory<Program> WithDatabase(string connectionString) =>
        _factory.WithWebHostBuilder(builder =>
            builder.ConfigureAppConfiguration(configuration =>
                configuration.AddInMemoryCollection(
                    new Dictionary<string, string?> { ["ConnectionStrings:DefaultConnection"] = connectionString }
                )
            )
        );

    public void Dispose() => _factory.Dispose();
}
