using System.Net;
using StackDuel.Server.Features.Users.Contracts;

namespace StackDuel.IntegrationTests.Users;

[Collection(IntegrationTestCollection.Name)]
public sealed class MyProfileEndpointTests(PostgresFixture postgres) : IDisposable
{
    private readonly ApiFactory _factory = new(postgres);
    private static readonly CancellationToken Token = TestContext.Current.CancellationToken;

    [Fact]
    public async Task ReturnsTheCallersProfile_IncludingPrivateFields()
    {
        const string Sub = "auth0|me-hit";
        await UserDatabase.InsertAsync(
            postgres,
            new SeedUser(Sub, "me_hit")
            {
                Bio = "my bio",
                ImageUrl = "https://example.com/me.png",
                IsPrivate = true,
            },
            Token
        );
        using var client = _factory.ClientFor(Sub);

        var response = await client.GetAsync("/api/v1/me", Token);
        var profile = await response.Content.ReadFromJsonAsync<MyUserProfile>(Token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("me_hit", profile!.Username);
        Assert.Equal("my bio", profile.Bio);
        Assert.Equal("https://example.com/me.png", profile.ImageUrl);
        Assert.True(profile.IsPrivate);
    }

    [Fact]
    public async Task SaysWhenTheUsernameCanChangeAgain()
    {
        const string Sub = "auth0|me-cooldown";
        DateTime changedAt = new(2026, 12, 1, 8, 30, 0, DateTimeKind.Utc);
        await UserDatabase.InsertAsync(
            postgres,
            new SeedUser(Sub, "me_cooldown") { UsernameLastChangedAt = changedAt },
            Token
        );
        using var client = _factory.ClientFor(Sub);

        var profile = await client.GetFromJsonAsync<MyUserProfile>("/api/v1/me", Token);

        Assert.Equal(changedAt.AddDays(30), profile!.UsernameChangeableAt!.Value.ToUniversalTime());
    }

    [Fact]
    public async Task ReturnsNotFound_WhenTheCallerHasNoProfileYet()
    {
        using var client = _factory.ClientFor("auth0|me-missing");

        var response = await client.GetAsync("/api/v1/me", Token);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task ReturnsUnauthorized_WithoutAToken()
    {
        using var client = _factory.AnonymousClient();

        var response = await client.GetAsync("/api/v1/me", Token);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task ReturnsUnauthorized_WhenTheTokenCarriesNoSubject()
    {
        using var client = _factory.ClientWithoutSubject();

        var response = await client.GetAsync("/api/v1/me", Token);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    public void Dispose() => _factory.Dispose();
}
