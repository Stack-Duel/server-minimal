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
            new SeedUser("auth0|public-hit", "public_hit") { Bio = "a bio", ImageUrl = "https://example.com/a.png" },
            Token
        );
        using var client = _factory.AnonymousClient();

        var response = await client.GetAsync("/api/v1/users/public_hit", Token);
        var profile = await response.Content.ReadFromJsonAsync<PublicUserProfile>(Token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("public_hit", profile!.Username);
        Assert.Equal("a bio", profile.Bio);
        Assert.Equal("https://example.com/a.png", profile.ImageUrl);
        Assert.False(profile.IsPrivate);
        Assert.NotEqual(default, profile.CreatedAt);
    }

    [Fact]
    public async Task MatchesTheUsernameCaseInsensitively()
    {
        await UserDatabase.InsertAsync(postgres, new SeedUser("auth0|public-case", "Public_Case"), Token);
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
    public async Task ReturnsTheProfile_WhenTheUserIsPrivate_AndFlagsIt()
    {
        await UserDatabase.InsertAsync(
            postgres,
            new SeedUser("auth0|public-private", "public_private")
            {
                Bio = "private bio",
                ImageUrl = "https://example.com/p.png",
                IsPrivate = true,
            },
            Token
        );
        using var client = _factory.AnonymousClient();

        var response = await client.GetAsync("/api/v1/users/public_private", Token);
        var profile = await response.Content.ReadFromJsonAsync<PublicUserProfile>(Token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("public_private", profile!.Username);
        Assert.Equal("private bio", profile.Bio);
        Assert.Equal("https://example.com/p.png", profile.ImageUrl);
        Assert.True(profile.IsPrivate);
    }

    public void Dispose() => _factory.Dispose();
}
