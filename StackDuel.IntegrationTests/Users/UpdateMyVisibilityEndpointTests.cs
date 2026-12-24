using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using StackDuel.Server.Features.Users.Contracts;

namespace StackDuel.IntegrationTests.Users;

[Collection(IntegrationTestCollection.Name)]
public sealed class UpdateMyVisibilityEndpointTests(PostgresFixture postgres) : IDisposable
{
    private readonly ApiFactory _factory = new(postgres);
    private static readonly CancellationToken Token = TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task SetsTheRequestedVisibility(bool initiallyPrivate, bool requested)
    {
        string sub = $"auth0|visibility-{initiallyPrivate}-{requested}";
        await UserDatabase.InsertAsync(
            postgres,
            new SeedUser(sub, $"vis_{initiallyPrivate}_{requested}".ToLowerInvariant())
            {
                IsPrivate = initiallyPrivate,
            },
            Token
        );
        using var client = _factory.ClientFor(sub);

        var response = await client.PutAsJsonAsync("/api/v1/me/visibility", new { isPrivate = requested }, Token);
        var profile = await response.Content.ReadFromJsonAsync<MyUserProfile>(Token);
        var stored = await UserDatabase.FindAsync(postgres, sub, Token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(requested, profile!.IsPrivate);
        Assert.Equal(requested, stored!.IsPrivate);
    }

    [Fact]
    public async Task LeavesTheRestOfTheProfileUnchanged()
    {
        const string Sub = "auth0|visibility-keeps-fields";
        await UserDatabase.InsertAsync(
            postgres,
            new SeedUser(Sub, "vis_keeps") { Bio = "keep me", ImageUrl = "https://example.com/keep.png" },
            Token
        );
        using var client = _factory.ClientFor(Sub);

        var response = await client.PutAsJsonAsync("/api/v1/me/visibility", new { isPrivate = true }, Token);
        var stored = await UserDatabase.FindAsync(postgres, Sub, Token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("vis_keeps", stored!.Username);
        Assert.Equal("keep me", stored.Bio);
        Assert.Equal("https://example.com/keep.png", stored.ImageUrl);
    }

    [Fact]
    public async Task FlagsThePublicProfileAsPrivate_ButKeepsItVisible()
    {
        const string Sub = "auth0|visibility-flags";
        await UserDatabase.InsertAsync(postgres, new SeedUser(Sub, "vis_flags") { Bio = "still here" }, Token);
        using var client = _factory.ClientFor(Sub);
        using var anonymous = _factory.AnonymousClient();

        await client.PutAsJsonAsync("/api/v1/me/visibility", new { isPrivate = true }, Token);
        var response = await anonymous.GetAsync("/api/v1/users/vis_flags", Token);
        var profile = await response.Content.ReadFromJsonAsync<PublicUserProfile>(Token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("still here", profile!.Bio);
        Assert.True(profile.IsPrivate);
    }

    [Fact]
    public async Task ReturnsNotFound_WhenTheCallerHasNoProfileYet()
    {
        using var client = _factory.ClientFor("auth0|visibility-missing");

        var response = await client.PutAsJsonAsync("/api/v1/me/visibility", new { isPrivate = true }, Token);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task ReturnsBadRequest_WhenIsPrivateIsMissing()
    {
        const string Sub = "auth0|visibility-missing-field";
        await UserDatabase.InsertAsync(postgres, new SeedUser(Sub, "vis_nofield") { IsPrivate = true }, Token);
        using var client = _factory.ClientFor(Sub);

        var response = await client.PutAsJsonAsync("/api/v1/me/visibility", new { }, Token);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Token));
        var stored = await UserDatabase.FindAsync(postgres, Sub, Token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains(body.RootElement.EnumerateArray(), error =>
            error.GetProperty("identifier").GetString() == "IsPrivate"
        );
        Assert.True(stored!.IsPrivate);
    }

    [Fact]
    public async Task ReturnsBadRequest_WhenIsPrivateIsNull()
    {
        const string Sub = "auth0|visibility-null";
        await UserDatabase.InsertAsync(postgres, new SeedUser(Sub, "vis_null") { IsPrivate = true }, Token);
        using var client = _factory.ClientFor(Sub);

        var response = await client.PutAsync("/api/v1/me/visibility", Json("""{ "isPrivate": null }"""), Token);
        var stored = await UserDatabase.FindAsync(postgres, Sub, Token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True(stored!.IsPrivate);
    }

    [Theory]
    [InlineData("""{ "isPrivate": "false" }""")]
    [InlineData("""{ "isPrivate": 0 }""")]
    [InlineData("""{ "isPrivate": false""")]
    [InlineData("not json")]
    [InlineData("")]
    public async Task ReturnsBadRequest_ForMalformedBodies(string body)
    {
        string suffix = Guid.NewGuid().ToString("N")[..8];
        string sub = $"auth0|visibility-malformed-{suffix}";
        await UserDatabase.InsertAsync(postgres, new SeedUser(sub, $"vis_bad_{suffix}") { IsPrivate = true }, Token);
        using var client = _factory.ClientFor(sub);

        var response = await client.PutAsync("/api/v1/me/visibility", Json(body), Token);
        var stored = await UserDatabase.FindAsync(postgres, sub, Token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.True(stored!.IsPrivate);
    }

    [Fact]
    public async Task OnlyChangesTheCallersOwnProfile()
    {
        const string Caller = "auth0|visibility-caller";
        const string Bystander = "auth0|visibility-bystander";
        await UserDatabase.InsertAsync(postgres, new SeedUser(Caller, "vis_caller"), Token);
        await UserDatabase.InsertAsync(postgres, new SeedUser(Bystander, "vis_bystander"), Token);
        using var client = _factory.ClientFor(Caller);

        var response = await client.PutAsJsonAsync("/api/v1/me/visibility", new { isPrivate = true }, Token);
        var caller = await UserDatabase.FindAsync(postgres, Caller, Token);
        var bystander = await UserDatabase.FindAsync(postgres, Bystander, Token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(caller!.IsPrivate);
        Assert.False(bystander!.IsPrivate);
    }

    [Fact]
    public async Task ReturnsUnauthorized_WithoutAToken()
    {
        using var client = _factory.AnonymousClient();

        var response = await client.PutAsJsonAsync("/api/v1/me/visibility", new { isPrivate = true }, Token);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task ReturnsUnauthorized_WhenTheTokenCarriesNoSubject()
    {
        using var client = _factory.ClientWithoutSubject();

        var response = await client.PutAsJsonAsync("/api/v1/me/visibility", new { isPrivate = true }, Token);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private static StringContent Json(string body) => new(body, Encoding.UTF8, "application/json");

    public void Dispose() => _factory.Dispose();
}
