using System.Net;
using StackDuel.IntegrationTests.Problems;
using StackDuel.IntegrationTests.Users;
using StackDuel.Server.Features.Problems.Contracts;
using StackDuel.Server.Features.Problems.Domain.Enums;
using StackDuel.Server.Features.Studio.Contracts;
using StackDuel.Server.Platform.Pagination;

namespace StackDuel.IntegrationTests.Studio;

[Collection(IntegrationTestCollection.Name)]
public sealed class StudioProblemEndpointTests(PostgresFixture postgres) : IDisposable
{
    private const string Url = "/api/v1/studio/problems";
    private static readonly string Question = new('q', 80);
    private readonly ApiFactory _factory = new(postgres);
    private static readonly CancellationToken Token = TestContext.Current.CancellationToken;

    [Fact]
    public async Task EveryEndpoint_RefusesAnonymousCallers()
    {
        using var client = _factory.AnonymousClient();

        var list = await client.GetAsync(Url, Token);
        var create = await client.PostAsJsonAsync(Url, Problem("Anonymous problem"), Token);

        Assert.Equal(HttpStatusCode.Unauthorized, list.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, create.StatusCode);
    }

    [Fact]
    public async Task EveryEndpoint_RefusesPlayersWithoutPermission()
    {
        await UserDatabase.InsertAsync(postgres, new SeedUser("auth0|studio-player", "studio_player"), Token);
        Guid id = await ProblemDatabase.InsertAsync(postgres, new SeedProblem("Studio refused"), Token);
        using var client = _factory.ClientFor("auth0|studio-player");

        HttpResponseMessage[] responses =
        [
            await client.GetAsync(Url, Token),
            await client.GetAsync($"{Url}/{id}", Token),
            await client.PostAsJsonAsync(Url, Problem("Refused problem"), Token),
            await client.PutAsJsonAsync($"{Url}/{id}", Problem("Refused problem"), Token),
            await client.PostAsync($"{Url}/{id}/archive", null, Token),
            await client.PostAsync($"{Url}/{id}/restore", null, Token),
        ];

        Assert.All(responses, response => Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode));
    }

    [Fact]
    public async Task Permissions_ListWhatTheCallerCanDo()
    {
        await UserDatabase.InsertAsync(postgres, new SeedUser("auth0|permissions-player", "perm_player"), Token);
        await StudioDatabase.AddAdminAsync(postgres, "auth0|permissions-admin", "perm_admin", Token);
        using var player = _factory.ClientFor("auth0|permissions-player");
        using var admin = _factory.ClientFor("auth0|permissions-admin");
        using var stranger = _factory.ClientFor("auth0|permissions-nobody");

        Assert.Equal(["submission:create"], await GetPermissionsAsync(player));
        Assert.Equal(["studio:problem:create", "submission:create"], await GetPermissionsAsync(admin));
        Assert.Empty(await GetPermissionsAsync(stranger));
    }

    [Fact]
    public async Task Create_SavesADraftThatPlayersCannotSee()
    {
        using var client = await AdminAsync("create");

        var response = await client.PostAsJsonAsync(Url, Problem("Studio Draft", 600, "Arrays", "arrays"), Token);
        var created = await response.Content.ReadFromJsonAsync<StudioProblemDetail>(Token);
        var read = await client.GetFromJsonAsync<StudioProblemDetail>($"{Url}/{created!.Id}", Token);
        var publicRead = await client.GetAsync($"/api/v1/problems/{created.Slug}", Token);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal($"{Url}/{created.Id}", response.Headers.Location?.ToString());
        Assert.Equal("studio-draft", created.Slug);
        Assert.Equal(ProblemStatus.Draft, created.Status);
        Assert.Equal(DifficultyTier.Intermediate, created.DifficultyTier);
        Assert.Equal(["arrays"], created.Tags);
        Assert.False(created.HasUnpublishedChanges);
        Assert.Null(created.PublishedVersion);
        Assert.Equal(created.Question, read!.Question);
        Assert.Equal(HttpStatusCode.NotFound, publicRead.StatusCode);
    }

    [Fact]
    public async Task Create_NumbersTheSlug_WhenTheTitleIsTaken()
    {
        using var client = await AdminAsync("slugs");

        var first = await CreateAsync(client, "Same Studio Title");
        var second = await CreateAsync(client, "Same Studio Title");
        var third = await CreateAsync(client, "Same studio title!");

        Assert.Equal("same-studio-title", first.Slug);
        Assert.Equal("same-studio-title-2", second.Slug);
        Assert.Equal("same-studio-title-3", third.Slug);
    }

    [Fact]
    public async Task Create_ReportsEveryInvalidField()
    {
        using var client = await AdminAsync("invalid");

        var response = await client.PostAsJsonAsync(
            Url,
            new SaveProblemRequest("ab", "short", 9000, ["not a tag"]),
            Token
        );
        string body = await response.Content.ReadAsStringAsync(Token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.All(["Title", "Question", "Difficulty", "Tags"], field => Assert.Contains($"\"{field}\"", body));
    }

    [Fact]
    public async Task Update_KeepsPublishedContentUntilItIsPublishedAgain()
    {
        using var client = await AdminAsync("update");
        Guid id = await ProblemDatabase.InsertAsync(
            postgres,
            new SeedProblem("Studio Published") { Tags = ["old-tag", "kept-tag"] },
            Token
        );
        await StudioDatabase.SetAuthorAsync(postgres, id, "st_update");

        var response = await client.PutAsJsonAsync(
            $"{Url}/{id}",
            Problem("Studio Renamed", 1500, "kept-tag", "new-tag"),
            Token
        );
        var saved = await response.Content.ReadFromJsonAsync<StudioProblemDetail>(Token);
        var published = await client.GetFromJsonAsync<ProblemDetail>("/api/v1/problems/studio-published", Token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("studio-published", saved!.Slug);
        Assert.Equal("Studio Renamed", saved.Title);
        Assert.Equal(["kept-tag", "new-tag"], saved.Tags);
        Assert.Equal(1, saved.PublishedVersion);
        Assert.True(saved.HasUnpublishedChanges);
        Assert.NotEqual(Question, published!.Question);
        Assert.Equal(300, published.Difficulty);
    }

    [Fact]
    public async Task Update_ClearsTheUnpublishedFlag_WhenTheContentMatchesAgain()
    {
        using var client = await AdminAsync("revert");
        Guid id = await ProblemDatabase.InsertAsync(postgres, new SeedProblem("Studio Reverted"), Token);
        await StudioDatabase.SetAuthorAsync(postgres, id, "st_revert");
        await client.PutAsJsonAsync($"{Url}/{id}", Problem("Studio Reverted", 900), Token);

        var response = await client.PutAsJsonAsync(
            $"{Url}/{id}",
            new SaveProblemRequest("Studio Reverted", new string('q', 60), 300, []),
            Token
        );
        var saved = await response.Content.ReadFromJsonAsync<StudioProblemDetail>(Token);

        Assert.False(saved!.HasUnpublishedChanges);
    }

    [Theory]
    [InlineData(ProblemStatus.Pending)]
    [InlineData(ProblemStatus.Archived)]
    public async Task Update_IsRefused_WhileLocked(ProblemStatus status)
    {
        using var client = await AdminAsync($"lock_{status}");
        var problem = await CreateAsync(client, $"Studio locked {status}");
        await StudioDatabase.SetStatusAsync(postgres, problem.Id, (short)status);

        var response = await client.PutAsJsonAsync($"{Url}/{problem.Id}", Problem("Changed title"), Token);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Theory]
    [InlineData(ProblemStatus.Published)]
    [InlineData(ProblemStatus.Draft)]
    public async Task ArchiveAndRestore_ReturnToTheEarlierStatus(ProblemStatus status)
    {
        using var client = await AdminAsync($"arch_{status}");
        Guid id = await ProblemDatabase.InsertAsync(
            postgres,
            new SeedProblem($"Studio archive {status}")
            {
                Status = status,
                Versions = status == ProblemStatus.Published ? [new SeedProblemVersion()] : [],
            },
            Token
        );
        await StudioDatabase.SetAuthorAsync(postgres, id, $"st_arch_{status}".ToLowerInvariant());

        var archived = await PostAsync(client, id, "archive");
        var archivedAgain = await client.PostAsync($"{Url}/{id}/archive", null, Token);
        var restored = await PostAsync(client, id, "restore");
        var restoredAgain = await client.PostAsync($"{Url}/{id}/restore", null, Token);

        Assert.Equal(ProblemStatus.Archived, archived.Status);
        Assert.Equal(HttpStatusCode.Conflict, archivedAgain.StatusCode);
        Assert.Equal(status, restored.Status);
        Assert.Equal(HttpStatusCode.Conflict, restoredAgain.StatusCode);
    }

    [Fact]
    public async Task Everyone_OnlyReachesTheirOwnProblems_EvenAdmins()
    {
        await StudioDatabase.AddAuthorAsync(postgres, "auth0|studio-author", "studio_author", Token);
        using var author = _factory.ClientFor("auth0|studio-author");
        using var admin = await AdminAsync("everyone");
        await ProblemDatabase.InsertAsync(postgres, new SeedProblem("Ownership check nobody"), Token);
        var own = await CreateAsync(author, "Ownership check author");
        var other = await CreateAsync(admin, "Ownership check admin");

        var authorPage = await ListAsync(author, "search=ownership check");
        var adminPage = await ListAsync(admin, "search=ownership check");
        HttpResponseMessage[] responses =
        [
            await admin.GetAsync($"{Url}/{own.Id}", Token),
            await admin.PutAsJsonAsync($"{Url}/{own.Id}", Problem("Taken over"), Token),
            await admin.PostAsync($"{Url}/{own.Id}/archive", null, Token),
            await admin.PostAsync($"{Url}/{own.Id}/restore", null, Token),
            await author.GetAsync($"{Url}/{other.Id}", Token),
        ];

        Assert.Equal([own.Id], authorPage.Results.Select(problem => problem.Id));
        Assert.Equal([other.Id], adminPage.Results.Select(problem => problem.Id));
        Assert.All(responses, response => Assert.Equal(HttpStatusCode.NotFound, response.StatusCode));
    }

    [Fact]
    public async Task List_FiltersByStatusAndPages()
    {
        using var client = await AdminAsync("list");
        var first = await CreateAsync(client, "Paging check one");
        var second = await CreateAsync(client, "Paging check two");
        var archived = await CreateAsync(client, "Paging check three");
        await PostAsync(client, archived.Id, "archive");

        var drafts = await ListAsync(client, "search=paging check&status=draft&size=1&page=2");
        var hidden = await ListAsync(client, "search=paging check&status=Archived");
        var wildcard = await ListAsync(client, "search=paging%25one");

        Assert.Equal(2, drafts.Total);
        Assert.Equal([first.Id], drafts.Results.Select(problem => problem.Id));
        Assert.Equal([archived.Id], hidden.Results.Select(problem => problem.Id));
        Assert.Empty(wildcard.Results);
        Assert.NotEqual(first.Id, second.Id);
    }

    [Theory]
    [InlineData("nothing")]
    [InlineData("1")]
    public async Task List_RefusesUnknownStatuses(string status)
    {
        using var client = await AdminAsync($"bad_{status}");

        var response = await client.GetAsync($"{Url}?status={status}", Token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private async Task<HttpClient> AdminAsync(string name)
    {
        string username = $"st_{name}".ToLowerInvariant();
        await StudioDatabase.AddAdminAsync(postgres, $"auth0|{username}", username, Token);

        return _factory.ClientFor($"auth0|{username}");
    }

    private static SaveProblemRequest Problem(string title, int difficulty = 400, params string[] tags) =>
        new(title, Question, difficulty, tags);

    private static async Task<StudioProblemDetail> CreateAsync(HttpClient client, string title)
    {
        var response = await client.PostAsJsonAsync(Url, Problem(title), Token);
        response.EnsureSuccessStatusCode();

        return (await response.Content.ReadFromJsonAsync<StudioProblemDetail>(Token))!;
    }

    private static async Task<StudioProblemDetail> PostAsync(HttpClient client, Guid id, string action)
    {
        var response = await client.PostAsync($"{Url}/{id}/{action}", null, Token);
        response.EnsureSuccessStatusCode();

        return (await response.Content.ReadFromJsonAsync<StudioProblemDetail>(Token))!;
    }

    private static async Task<PageResult<StudioProblemListItem>> ListAsync(HttpClient client, string query) =>
        (await client.GetFromJsonAsync<PageResult<StudioProblemListItem>>($"{Url}?{query}", Token))!;

    private static async Task<string[]> GetPermissionsAsync(HttpClient client) =>
        (await client.GetFromJsonAsync<string[]>("/api/v1/me/permissions", Token))!;

    public void Dispose() => _factory.Dispose();
}
