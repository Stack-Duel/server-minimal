using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;

namespace StackDuel.IntegrationTests.Users;

public sealed class ProfileEndpointTests(ProfileApiFactory factory) : IClassFixture<ProfileApiFactory>
{
    [Fact]
    public async Task PublicProfile_IsAnonymousAndReachesCurrentEmptyHandler()
    {
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/api/v1/users/example-player", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal("DENY", response.Headers.GetValues("X-Frame-Options").Single());
    }

    [Fact]
    public async Task PreflightRequest_AllowsConfiguredDevelopmentOrigin()
    {
        using var client = factory.CreateClient();
        using HttpRequestMessage request = new(HttpMethod.Options, "/api/v1/users/example-player");
        request.Headers.Add("Origin", "http://localhost:3000");
        request.Headers.Add("Access-Control-Request-Method", "GET");

        var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal("http://localhost:3000", response.Headers.GetValues("Access-Control-Allow-Origin").Single());
    }

    [Fact]
    public async Task GetMyProfile_RequiresAuthentication()
    {
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/api/v1/me", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task UpsertMyProfile_RequiresAuthentication()
    {
        using var client = factory.CreateClient();

        var response = await client.PutAsJsonAsync(
            "/api/v1/me",
            new { username = "valid_name" },
            TestContext.Current.CancellationToken
        );

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task GetMyProfile_WithAuthenticatedSubject_ReachesCurrentEmptyHandler()
    {
        using var client = AuthenticatedClient();

        var response = await client.GetAsync("/api/v1/me", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
    }

    [Fact]
    public async Task GetMyProfile_RejectsAuthenticatedPrincipalWithoutSubject()
    {
        using var client = AuthenticatedClient("no-sub");

        var response = await client.GetAsync("/api/v1/me", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData("bad name", "https://example.com/avatar.png")]
    [InlineData("valid_name", "javascript:alert(1)")]
    public async Task UpsertMyProfile_InvalidInputReturnsValidationProblem(string username, string imageUrl)
    {
        using var client = AuthenticatedClient();

        var response = await client.PutAsJsonAsync(
            "/api/v1/me",
            new
            {
                username,
                bio = "bio",
                imageUrl,
            },
            TestContext.Current.CancellationToken
        );

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        using var body = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)
        );
        Assert.Equal(JsonValueKind.Array, body.RootElement.ValueKind);
        Assert.NotEmpty(body.RootElement.EnumerateArray());
        Assert.All(body.RootElement.EnumerateArray(), error =>
            Assert.False(string.IsNullOrWhiteSpace(error.GetProperty("identifier").GetString()))
        );
    }

    [Fact]
    public async Task UpsertMyProfile_ValidInputReachesCurrentEmptyHandler()
    {
        using var client = AuthenticatedClient();

        var response = await client.PutAsJsonAsync(
            "/api/v1/me",
            new
            {
                username = "valid_name",
                bio = "profile bio",
                imageUrl = "https://example.com/avatar.png",
            },
            TestContext.Current.CancellationToken
        );

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
    }

    private HttpClient AuthenticatedClient(string token = "with-sub")
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Test", token);
        return client;
    }
}
