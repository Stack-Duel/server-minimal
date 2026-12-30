using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using StackDuel.Kernel.Domain;
using StackDuel.Kernel.Messaging;
using StackDuel.Server.Features.Users.Contracts;
using StackDuel.Server.Features.Users.Domain.Events;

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

    [Theory]
    [InlineData("upsert_omitted", "{}")]
    [InlineData("upsert_nulls", """{ "bio": null, "imageUrl": null }""")]
    public async Task KeepsTheBioAndImage_WhenTheyAreMissing(string username, string details)
    {
        var stored = await SaveOverExistingProfile(username, details);

        Assert.Equal("old bio", stored.Bio);
        Assert.Equal("https://example.com/old.png", stored.ImageUrl);
    }

    [Theory]
    [InlineData("upsert_clear", """{ "bio": "", "imageUrl": "" }""")]
    [InlineData("upsert_blank", """{ "bio": "  ", "imageUrl": "  " }""")]
    public async Task ClearsTheBioAndImage_WhenTheyAreEmpty(string username, string details)
    {
        var stored = await SaveOverExistingProfile(username, details);

        Assert.Null(stored.Bio);
        Assert.Null(stored.ImageUrl);
    }

    [Theory]
    [InlineData("upsert_bio_only", """{ "bio": "new bio" }""", "new bio", "https://example.com/old.png")]
    [InlineData(
        "upsert_image_only",
        """{ "imageUrl": "https://example.com/new.png" }""",
        "old bio",
        "https://example.com/new.png"
    )]
    [InlineData("upsert_drop_bio", """{ "bio": "" }""", null, "https://example.com/old.png")]
    public async Task ChangesOnlyTheFieldsThatWereSent(string username, string details, string? bio, string? imageUrl)
    {
        var stored = await SaveOverExistingProfile(username, details);

        Assert.Equal(bio, stored.Bio);
        Assert.Equal(imageUrl, stored.ImageUrl);
    }

    [Fact]
    public async Task StoresNothing_WhenANewProfileHasAnEmptyBioAndImage()
    {
        const string Sub = "auth0|upsert-new-empty";
        using var client = _factory.ClientFor(Sub);

        var response = await client.PutAsJsonAsync(
            "/api/v1/me",
            new
            {
                username = "upsert_new_empty",
                bio = "",
                imageUrl = "",
            },
            Token
        );
        var stored = await UserDatabase.FindAsync(postgres, Sub, Token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Null(stored!.Bio);
        Assert.Null(stored.ImageUrl);
    }

    [Fact]
    public async Task AnnouncesANewUserOnce()
    {
        const string Sub = "auth0|upsert-event";
        RecordingDispatcher dispatcher = new();
        await using var factory = FactoryWith(dispatcher);
        using var client = ClientFor(factory, Sub);

        await client.PutAsJsonAsync("/api/v1/me", new { username = "upsert_event" }, Token);
        await client.PutAsJsonAsync("/api/v1/me", new { username = "upsert_event", bio = "later" }, Token);
        var stored = await UserDatabase.FindAsync(postgres, Sub, Token);

        Assert.Equal([new UserCreatedDomainEvent(stored!.Id)], dispatcher.Events);
    }

    [Fact]
    public async Task DoesNotSaveANewUser_WhenAnnouncingThemFails()
    {
        const string Sub = "auth0|upsert-event-fails";
        await using var factory = FactoryWith(new FailingDispatcher());
        using var client = ClientFor(factory, Sub);

        var response = await client.PutAsJsonAsync("/api/v1/me", new { username = "upsert_fails" }, Token);

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Null(await UserDatabase.FindAsync(postgres, Sub, Token));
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

    private async Task<StoredUser> SaveOverExistingProfile(string username, string details)
    {
        string sub = $"auth0|{username}";
        await UserDatabase.InsertAsync(
            postgres,
            new SeedUser(sub, username) { Bio = "old bio", ImageUrl = "https://example.com/old.png" },
            Token
        );
        using var client = _factory.ClientFor(sub);
        var body = JsonSerializer.Deserialize<Dictionary<string, string?>>(details)!;
        body["username"] = username;

        var response = await client.PutAsJsonAsync("/api/v1/me", body, Token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await UserDatabase.FindAsync(postgres, sub, Token))!;
    }

    private WebApplicationFactory<Program> FactoryWith(IDomainEventDispatcher dispatcher) =>
        _factory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services => services.AddSingleton(dispatcher))
        );

    private static HttpClient ClientFor(WebApplicationFactory<Program> factory, string sub)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            TestAuthenticationHandler.SchemeName,
            sub
        );
        return client;
    }

    public void Dispose() => _factory.Dispose();

    private sealed class FailingDispatcher : IDomainEventDispatcher
    {
        public ValueTask DispatchAsync(IEnumerable<IDomainEvent> domainEvents, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("The handler failed.");
    }

    private sealed class RecordingDispatcher : IDomainEventDispatcher
    {
        public List<IDomainEvent> Events { get; } = [];

        public ValueTask DispatchAsync(IEnumerable<IDomainEvent> domainEvents, CancellationToken cancellationToken)
        {
            Events.AddRange(domainEvents);
            return ValueTask.CompletedTask;
        }
    }
}
