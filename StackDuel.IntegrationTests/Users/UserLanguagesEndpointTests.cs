using System.Net;
using System.Text;
using System.Text.Json;
using Npgsql;
using StackDuel.Server.Features.Languages.Contracts;
using StackDuel.Server.Features.Users.Contracts;

namespace StackDuel.IntegrationTests.Users;

[Collection(IntegrationTestCollection.Name)]
public sealed class UserLanguagesEndpointTests(PostgresFixture postgres) : IDisposable
{
    private const string MyLanguages = "/api/v1/me/languages";

    private readonly ApiFactory _factory = new(postgres);
    private static readonly CancellationToken Token = TestContext.Current.CancellationToken;

    [Fact]
    public async Task SavesLanguagesInTheGivenOrder()
    {
        using var client = await ClientWithProfile("lang_order");

        var response = await Save(client, "cpp", "javascript", "python");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(["cpp", "javascript", "python"], await Slugs(response));
        Assert.Equal(["cpp", "javascript", "python"], await Slugs(await client.GetAsync(MyLanguages, Token)));
    }

    [Fact]
    public async Task ReplacesTheEarlierLanguages()
    {
        using var client = await ClientWithProfile("lang_replace");
        await Save(client, "cpp", "javascript", "python");

        await Save(client, "python", "cpp");

        Assert.Equal(["python", "cpp"], await Slugs(await client.GetAsync(MyLanguages, Token)));
    }

    [Theory]
    [InlineData("lang_setup")]
    [InlineData("lang_setup_empty")]
    public async Task FinishesAccountSetup_EvenWithNoLanguages(string username)
    {
        using var client = await ClientWithProfile(username);
        var before = await client.GetFromJsonAsync<MyUserProfile>("/api/v1/me", Token);

        await Save(client, username == "lang_setup" ? ["java"] : []);
        var after = await client.GetFromJsonAsync<MyUserProfile>("/api/v1/me", Token);

        Assert.False(before!.IsSetupComplete);
        Assert.True(after!.IsSetupComplete);
    }

    [Theory]
    [InlineData("lang_unknown", """{ "languages": ["python", "cobol"] }""")]
    [InlineData("lang_inactive", """{ "languages": ["python", "csharp"] }""")]
    [InlineData("lang_nullitem", """{ "languages": ["python", null] }""")]
    [InlineData("lang_repeated", """{ "languages": ["python", "python"] }""")]
    [InlineData("lang_null", """{ "languages": null }""")]
    [InlineData("lang_missing", "{}")]
    public async Task RejectsInvalidLanguages_AndKeepsTheSavedOnes(string username, string body)
    {
        using var client = await ClientWithProfile(username);
        await Save(client, "cpp");

        var response = await client.PutAsync(
            MyLanguages,
            new StringContent(body, Encoding.UTF8, "application/json"),
            Token
        );
        using var errors = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Token));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Languages", errors.RootElement[0].GetProperty("identifier").GetString());
        Assert.Equal(["cpp"], await Slugs(await client.GetAsync(MyLanguages, Token)));
    }

    [Fact]
    public async Task OnlyChangesTheCallersOwnLanguages()
    {
        using var bystander = await ClientWithProfile("lang_bystander");
        using var caller = await ClientWithProfile("lang_caller");
        await Save(bystander, "java");

        await Save(caller, "python");

        Assert.Equal(["java"], await Slugs(await bystander.GetAsync(MyLanguages, Token)));
    }

    [Fact]
    public async Task ReturnsNotFound_WhenTheCallerHasNoProfileYet()
    {
        using var client = _factory.ClientFor("auth0|lang-no-profile");

        var response = await Save(client, "java");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task ReturnsUnauthorized_WithoutASubject()
    {
        using var anonymous = _factory.AnonymousClient();
        using var noSubject = _factory.ClientWithoutSubject();

        foreach (var client in new[] { anonymous, noSubject })
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(MyLanguages, Token)).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await Save(client, "java")).StatusCode);
        }
    }

    [Fact]
    public async Task ShowsLanguagesPublicly_UntilTheProfileIsPrivate()
    {
        using var client = await ClientWithProfile("Lang_Public");
        using var anonymous = _factory.AnonymousClient();
        await Save(client, "cpp", "java");

        string[] whenPublic = await Slugs(await anonymous.GetAsync("/api/v1/users/lang_public/languages", Token));
        await client.PutAsJsonAsync("/api/v1/me/visibility", new { isPrivate = true }, Token);
        string[] whenPrivate = await Slugs(await anonymous.GetAsync("/api/v1/users/lang_public/languages", Token));

        Assert.Equal(["cpp", "java"], whenPublic);
        Assert.Empty(whenPrivate);
        Assert.Equal(["cpp", "java"], await Slugs(await client.GetAsync(MyLanguages, Token)));
    }

    [Fact]
    public async Task HidesRetiredLanguages_AndRejectsSavingThem()
    {
        using var client = await ClientWithProfile("lang_retired");
        using var anonymous = _factory.AnonymousClient();
        await Save(client, "cpp", "java");

        await SetActive("cpp", false);
        try
        {
            var all = await anonymous.GetFromJsonAsync<List<LanguageDetail>>("/api/v1/languages", Token);

            Assert.DoesNotContain(all!, language => language.Slug == "cpp");
            Assert.Equal(["java"], await Slugs(await client.GetAsync(MyLanguages, Token)));
            Assert.Equal(
                ["java"],
                await Slugs(await anonymous.GetAsync("/api/v1/users/lang_retired/languages", Token))
            );
            Assert.Equal(HttpStatusCode.BadRequest, (await Save(client, "cpp")).StatusCode);
        }
        finally
        {
            await SetActive("cpp", true);
        }

        Assert.Equal(["cpp", "java"], await Slugs(await client.GetAsync(MyLanguages, Token)));
    }

    private async Task SetActive(string slug, bool isActive)
    {
        await using NpgsqlConnection connection = new(postgres.ConnectionString);
        await connection.OpenAsync(Token);
        await using var command = connection.CreateCommand();
        command.CommandText = "update languages set is_active = @isActive where slug = @slug";
        command.Parameters.AddWithValue("isActive", isActive);
        command.Parameters.AddWithValue("slug", slug);
        await command.ExecuteNonQueryAsync(Token);
    }

    private async Task<HttpClient> ClientWithProfile(string username)
    {
        string sub = $"auth0|{username}";
        await UserDatabase.InsertAsync(postgres, new SeedUser(sub, username), Token);
        return _factory.ClientFor(sub);
    }

    private static Task<HttpResponseMessage> Save(HttpClient client, params string[] languages) =>
        client.PutAsJsonAsync(MyLanguages, new { languages }, Token);

    private static async Task<string[]> Slugs(HttpResponseMessage response) =>
        [
            .. (await response.Content.ReadFromJsonAsync<List<LanguageSummary>>(Token))!.Select(language =>
                language.Slug
            ),
        ];

    public void Dispose() => _factory.Dispose();
}
