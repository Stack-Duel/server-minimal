using System.Net;

namespace StackDuel.IntegrationTests;

[Collection(IntegrationTestCollection.Name)]
public sealed class ApiConventionTests(PostgresFixture postgres) : IDisposable
{
    private readonly ApiFactory _factory = new(postgres);
    private static readonly CancellationToken Token = TestContext.Current.CancellationToken;

    [Fact]
    public async Task UnknownRoute_ReturnsNotFound()
    {
        using var client = _factory.AnonymousClient();

        var response = await client.GetAsync("/not-a-route", Token);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task UnversionedRoute_IsNotServed()
    {
        using var client = _factory.AnonymousClient();

        var response = await client.GetAsync("/users/anyone", Token);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Responses_CarrySecurityHeaders()
    {
        using var client = _factory.AnonymousClient();

        var response = await client.GetAsync("/api/v1/users/nobody_here", Token);

        Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal("DENY", response.Headers.GetValues("X-Frame-Options").Single());
    }

    [Fact]
    public async Task ErrorResponses_UseProblemJson()
    {
        using var client = _factory.AnonymousClient();

        var response = await client.GetAsync("/api/v1/users/nobody_here", Token);

        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task PreflightRequest_AllowsTheConfiguredOrigin()
    {
        using var client = _factory.AnonymousClient();
        using HttpRequestMessage request = new(HttpMethod.Options, "/api/v1/users/anyone");
        request.Headers.Add("Origin", "http://localhost:3000");
        request.Headers.Add("Access-Control-Request-Method", "GET");

        var response = await client.SendAsync(request, Token);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal("http://localhost:3000", response.Headers.GetValues("Access-Control-Allow-Origin").Single());
    }

    public void Dispose() => _factory.Dispose();
}
