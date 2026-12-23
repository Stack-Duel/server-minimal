using System.Net;
using System.Net.Http.Json;
using StackDuel.Server.Features.Users.Contracts;

namespace StackDuel.IntegrationTests.Users;

[Collection(IntegrationTestCollection.Name)]
public sealed class PublicProfileEndpointTests(PostgresFixture postgres) : IDisposable
{
    private readonly ApiFactory _factory = new(postgres);
    private static readonly CancellationToken Token = TestContext.Current.CancellationToken;

    [Fact]
    public async Task ReturnsTheProfile_WhenTheUserIsPublic()
    {
        await UserDatabase.InsertAsync(
            postgres,
            "auth0|public-hit",
            "public_hit",
            bio: "a bio",
            imageUrl: "https://example.com/a.png",
            cancellationToken: Token
        );
        using var client = _factory.AnonymousClient();

        var response = await client.GetAsync("/api/v1/users/public_hit", Token);
        var profile = await response.Content.ReadFromJsonAsync<PublicUserProfile>(Token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("public_hit", profile!.Username);
        Assert.Equal("a bio", profile.Bio);
        Assert.Equal("https://example.com/a.png", profile.ImageUrl);
        Assert.NotEqual(default, profile.CreatedAt);
    }

    [Fact]
    public async Task MatchesTheUsernameCaseInsensitively()
    {
        await UserDatabase.InsertAsync(postgres, "auth0|public-case", "Public_Case", cancellationToken: Token);
        using var client = _factory.AnonymousClient();

        var response = await client.GetAsync("/api/v1/users/PUBLIC_CASE", Token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task ReturnsNotFound_WhenNoSuchUsernameExists()
    {
        using var client = _factory.AnonymousClient();

        var response = await client.GetAsync("/api/v1/users/nobody_here", Token);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task ReturnsNotFound_WhenTheProfileIsPrivate()
    {
        await UserDatabase.InsertAsync(
            postgres,
            "auth0|public-private",
            "public_private",
            isPrivate: true,
            cancellationToken: Token
        );
        using var client = _factory.AnonymousClient();

        var response = await client.GetAsync("/api/v1/users/public_private", Token);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    public void Dispose() => _factory.Dispose();
}
