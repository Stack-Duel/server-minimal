using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using StackDuel.Server.Features.Users.Contracts;

namespace StackDuel.IntegrationTests.Users;

[Collection(IntegrationTestCollection.Name)]
public sealed class UpsertMyProfileEndpointTests(PostgresFixture postgres) : IDisposable
{
    private readonly ApiFactory _factory = new(postgres);
    private static readonly CancellationToken Token = TestContext.Current.CancellationToken;

    [Fact]
    public async Task CreatesTheProfile_WhenTheCallerHasNoneYet()
    {
        const string Sub = "auth0|upsert-create";
        using var client = _factory.ClientFor(Sub);

        var response = await client.PutAsJsonAsync(
            "/api/v1/me",
            new
            {
                username = "upsert_create",
                bio = "fresh bio",
                imageUrl = "https://example.com/new.png",
            },
            Token
        );
        var profile = await response.Content.ReadFromJsonAsync<MyUserProfile>(Token);
        var stored = await UserDatabase.FindAsync(postgres, Sub, Token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("upsert_create", profile!.Username);
        Assert.Equal("fresh bio", profile.Bio);
        Assert.NotNull(stored);
        Assert.Equal("upsert_create", stored!.Username);
        Assert.Equal("https://example.com/new.png", stored.ImageUrl);
    }

    [Fact]
    public async Task UpdatesTheProfile_WhenTheCallerAlreadyExists()
    {
        const string Sub = "auth0|upsert-update";
        await UserDatabase.InsertAsync(postgres, new SeedUser(Sub, "upsert_update") { Bio = "old bio" }, Token);
        using var client = _factory.ClientFor(Sub);

        var response = await client.PutAsJsonAsync(
            "/api/v1/me",
            new
            {
                username = "upsert_update",
                bio = "new bio",
                imageUrl = "http://example.com/plain.png",
            },
            Token
        );
        var stored = await UserDatabase.FindAsync(postgres, Sub, Token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("new bio", stored!.Bio);
    }

    [Fact]
    public async Task ReturnsConflict_WhenTheUsernameBelongsToAnotherUser()
    {
        await UserDatabase.InsertAsync(postgres, new SeedUser("auth0|upsert-owner", "taken_name"), Token);
        using var client = _factory.ClientFor("auth0|upsert-thief");

        var response = await client.PutAsJsonAsync("/api/v1/me", new { username = "taken_name" }, Token);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task ReturnsConflict_WhenTheUsernameChangedInsideTheCooldown()
    {
        const string Sub = "auth0|upsert-cooldown";
        await UserDatabase.InsertAsync(
            postgres,
            new SeedUser(Sub, "cooldown_name") { UsernameLastChangedAt = DateTime.UtcNow.AddDays(-1) },
            Token
        );
        using var client = _factory.ClientFor(Sub);

        var response = await client.PutAsJsonAsync("/api/v1/me", new { username = "cooldown_new" }, Token);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task ReturnsUnauthorized_WithoutAToken()
    {
        using var client = _factory.AnonymousClient();

        var response = await client.PutAsJsonAsync("/api/v1/me", new { username = "anon_name" }, Token);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task ReturnsUnauthorized_WhenTheTokenCarriesNoSubject()
    {
        using var client = _factory.ClientWithoutSubject();

        var response = await client.PutAsJsonAsync("/api/v1/me", new { username = "nosub_name" }, Token);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData("bad name", null, null)]
    [InlineData("", null, null)]
    [InlineData("way_too_long_username_here", null, null)]
    [InlineData("valid_name", null, "javascript:alert(1)")]
    [InlineData("valid_name", null, "not-an-absolute-url")]
    public async Task ReturnsBadRequest_ForInvalidInput(string username, string? bio, string? imageUrl)
    {
        using var client = _factory.ClientFor("auth0|upsert-invalid");

        var response = await client.PutAsJsonAsync(
            "/api/v1/me",
            new
            {
                username,
                bio,
                imageUrl,
            },
            Token
        );

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task ValidationProblem_IdentifiesTheOffendingField()
    {
        using var client = _factory.ClientFor("auth0|upsert-problem-shape");

        var response = await client.PutAsJsonAsync("/api/v1/me", new { username = "bad name" }, Token);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Token));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(JsonValueKind.Array, body.RootElement.ValueKind);
        Assert.Contains(body.RootElement.EnumerateArray(), error =>
            error.GetProperty("identifier").GetString() == "Username"
        );
    }

    public void Dispose() => _factory.Dispose();
}
