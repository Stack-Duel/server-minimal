using System.Net;
using Dapper;
using Npgsql;
using StackDuel.IntegrationTests.Problems;
using StackDuel.Server.Features.Submissions.Contracts;
using StackDuel.Server.Features.Submissions.Domain.Enums;
using StackDuel.Server.Features.Users.Contracts;
using StackDuel.Server.Platform.Pagination;

namespace StackDuel.IntegrationTests.Submissions;

[Collection(IntegrationTestCollection.Name)]
public sealed class SubmissionHistoryEndpointTests(PostgresFixture postgres) : IAsyncLifetime
{
    private const string ProblemUrl = "/api/v1/problems/history-problem/submissions";

    private static readonly CancellationToken Token = TestContext.Current.CancellationToken;
    private static readonly DateTime Now = DateTime.UtcNow;

    private readonly ApiFactory _factory = new(postgres);
    private readonly Player _me = new();
    private readonly Player _other = new();
    private Guid _setup;

    private sealed record Player
    {
        public string Sub { get; } = $"auth0|{Guid.NewGuid():N}";
        public string Name { get; } = $"p{Guid.NewGuid():N}"[..20];
        public string Url => $"/api/v1/users/{Name}";
    }

    public async ValueTask InitializeAsync()
    {
        await ExecuteAsync("delete from submissions");

        foreach (Player player in (Player[])[_me, _other])
        {
            using var client = _factory.ClientFor(player.Sub);
            var response = await client.PutAsJsonAsync(
                "/api/v1/me",
                new UpsertMyProfileRequest(player.Name, null, null),
                Token
            );
            response.EnsureSuccessStatusCode();
        }

        Guid problem = await ProblemDatabase.InsertAsync(postgres, new SeedProblem("History Problem"), Token);
        _setup = await ProblemSetupDatabase.PublishAsync(
            postgres,
            problem,
            ProblemSetupDatabase.Python,
            "3.14",
            new SeedSetup
            {
                TestType = "stdio",
                EntryPoint = null,
                Signature = null,
                TestCases = [new("\"1\"", "\"1\"")],
            },
            Token
        );
    }

    public async ValueTask DisposeAsync()
    {
        await ExecuteAsync("delete from submissions");
        await _factory.DisposeAsync();
    }

    [Fact]
    public async Task AProblem_ListsEveryonesSubmissions_WithoutRuns()
    {
        await SubmitAsync(_other, Now.AddHours(-2), status: "wrong_answer");
        Guid mine = await SubmitAsync(_me, Now.AddHours(-1), code: "print(1)");
        await SubmitAsync(_me, Now, kind: "run");

        var page = await ReadAsync<PageResult<ProblemSubmission>>(ProblemUrl, _me);

        Assert.Equal(2, page.Total);
        Assert.Equal([_me.Name, _other.Name], page.Results.Select(submission => submission.Username));
        ProblemSubmission first = page.Results[0];
        Assert.Equal((mine, SubmissionStatus.Accepted, "print(1)"), (first.Id, first.Status, first.SourceCode));
        Assert.Equal(
            ("Python", "3.14", 25, 3200),
            (first.Language, first.LanguageVersion, first.RuntimeMs, first.MemoryKb)
        );
        Assert.Equal(SubmissionStatus.WrongAnswer, page.Results[1].Status);
    }

    [Theory]
    [InlineData("?mine=true", "b,a")]
    [InlineData("?oldestFirst=true", "a,other,b")]
    [InlineData("?mine=true&oldestFirst=true", "a,b")]
    [InlineData("?size=2", "b,other")]
    [InlineData("?size=2&page=2", "a")]
    [InlineData("?size=2&page=2&oldestFirst=true", "b")]
    public async Task AProblem_FiltersSortsAndPages(string query, string expected)
    {
        await SubmitAsync(_me, Now.AddHours(-3), code: "a");
        await SubmitAsync(_other, Now.AddHours(-2), code: "other");
        await SubmitAsync(_me, Now.AddHours(-1), code: "b");

        var page = await ReadAsync<PageResult<ProblemSubmission>>(ProblemUrl + query, _me);

        Assert.Equal(expected, string.Join(",", page.Results.Select(submission => submission.SourceCode)));
    }

    [Fact]
    public async Task AProblem_LeavesOutSubmissionsAfterTheTimestamp()
    {
        await SubmitAsync(_me, Now.AddHours(-3), code: "old");
        await SubmitAsync(_me, Now.AddHours(-1), code: "new");

        var page = await ReadAsync<PageResult<ProblemSubmission>>($"{ProblemUrl}?timestamp={Now.AddHours(-2):O}", _me);

        Assert.Equal("old", Assert.Single(page.Results).SourceCode);
        Assert.Equal(1, page.Total);
    }

    [Theory]
    [InlineData("submit", "accepted", HttpStatusCode.OK)]
    [InlineData("submit", "wrong_answer", HttpStatusCode.Forbidden)]
    [InlineData("run", "accepted", HttpStatusCode.Forbidden)]
    public async Task AProblem_ShowsOtherPlayersCode_OnlyAfterSolvingIt(
        string kind,
        string status,
        HttpStatusCode expected
    )
    {
        await SubmitAsync(_other, Now, code: "spoiler");
        await SubmitAsync(_me, Now, kind, status);
        using var client = _factory.ClientFor(_me.Sub);

        var response = await client.GetAsync(ProblemUrl, Token);
        string mine = await client.GetStringAsync($"{ProblemUrl}?mine=true", Token);

        Assert.Equal(expected, response.StatusCode);
        Assert.Equal(
            expected == HttpStatusCode.OK,
            (await response.Content.ReadAsStringAsync(Token)).Contains("spoiler", StringComparison.Ordinal)
        );
        Assert.DoesNotContain("spoiler", mine, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AProblem_IsNotUnlocked_BySolvingAnother()
    {
        await SubmitAsync(_me, Now);
        using var client = _factory.ClientFor(_me.Sub);

        var response = await client.GetAsync("/api/v1/problems/another-problem/submissions", Token);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task AProblem_NeedsALogin()
    {
        using var client = _factory.AnonymousClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(ProblemUrl, Token)).StatusCode);
    }

    [Fact]
    public async Task APrivatePlayer_IsHiddenFromEveryoneElse()
    {
        await SubmitAsync(_me, Now);
        await using NpgsqlConnection connection = new(postgres.ConnectionString);
        await connection.ExecuteAsync("update users set is_private = true where sub = @sub", new { sub = _me.Sub });

        foreach (Player? viewer in (Player?[])[_other, null])
        {
            Assert.Equal(0, (await PlayerPageAsync(viewer)).Total);
            Assert.Empty((await PlayerPageAsync(viewer)).Results);
            Assert.Empty(await ReadAsync<SubmissionDay[]>($"{_me.Url}/submission-days", viewer));
        }

        await SubmitAsync(_other, Now);
        var seenByOthers = await ReadAsync<PageResult<ProblemSubmission>>(ProblemUrl, _other);
        Assert.Equal(_other.Name, Assert.Single(seenByOthers.Results).Username);

        Assert.Single((await PlayerPageAsync(_me)).Results);
        Assert.Single(await ReadAsync<SubmissionDay[]>($"{_me.Url}/submission-days", _me));
        Assert.Equal(2, (await ReadAsync<PageResult<ProblemSubmission>>(ProblemUrl, _me)).Total);
    }

    [Fact]
    public async Task APlayer_ListsTheirSubmissions_WithoutCode()
    {
        await SubmitAsync(_me, Now.AddHours(-1), code: "secret-code");
        await SubmitAsync(_me, Now, status: "wrong_answer");
        await SubmitAsync(_me, Now, kind: "run");
        await SubmitAsync(_other, Now);
        using var client = _factory.AnonymousClient();

        string json = await client.GetStringAsync($"/api/v1/users/{_me.Name.ToUpperInvariant()}/submissions", Token);
        var page = await PlayerPageAsync(null);

        Assert.Contains("history-problem", json, StringComparison.Ordinal);
        Assert.DoesNotContain("secret-code", json, StringComparison.Ordinal);
        Assert.Equal(2, page.Total);
        Assert.Equal(
            [SubmissionStatus.WrongAnswer, SubmissionStatus.Accepted],
            page.Results.Select(item => item.Status)
        );
        Assert.Equal(
            ("history-problem", "History Problem"),
            (page.Results[0].ProblemSlug, page.Results[0].ProblemTitle)
        );
        Assert.Equal(("Python", "3.14"), (page.Results[0].Language, page.Results[0].LanguageVersion));
    }

    [Fact]
    public async Task APlayer_HasSubmissionsCountedByDay_ForAYear()
    {
        DateTime noon = Now.Date.AddHours(-12);
        await SubmitAsync(_me, noon);
        await SubmitAsync(_me, noon.AddMinutes(1));
        await SubmitAsync(_me, noon.AddDays(-3));
        await SubmitAsync(_me, noon.AddDays(-400));
        await SubmitAsync(_me, noon, kind: "run");

        var days = await ReadAsync<SubmissionDay[]>($"{_me.Url}/submission-days", null);

        DateOnly yesterday = DateOnly.FromDateTime(noon);
        Assert.Equal([new SubmissionDay(yesterday.AddDays(-3), 1), new SubmissionDay(yesterday, 2)], days);
    }

    [Fact]
    public async Task AnUnpublishedProblem_IsLeftOut()
    {
        await SubmitAsync(_me, Now);
        await ExecuteAsync("update problems set status = 1 where slug = 'history-problem'");

        try
        {
            Assert.Empty((await PlayerPageAsync(_me)).Results);
            Assert.Empty((await ReadAsync<PageResult<ProblemSubmission>>(ProblemUrl, _me)).Results);
        }
        finally
        {
            await ExecuteAsync("update problems set status = 2 where slug = 'history-problem'");
        }
    }

    private Task<PageResult<PlayerSubmission>> PlayerPageAsync(Player? viewer) =>
        ReadAsync<PageResult<PlayerSubmission>>($"{_me.Url}/submissions", viewer);

    private async Task<T> ReadAsync<T>(string url, Player? viewer)
    {
        using var client = viewer is null ? _factory.AnonymousClient() : _factory.ClientFor(viewer.Sub);

        return (await client.GetFromJsonAsync<T>(url, Token))!;
    }

    private async Task<Guid> SubmitAsync(
        Player player,
        DateTime at,
        string kind = "submit",
        string status = "accepted",
        string code = "code"
    )
    {
        Guid id = Guid.CreateVersion7();
        await using NpgsqlConnection connection = new(postgres.ConnectionString);
        await connection.ExecuteAsync(
            """
            insert into submissions (id, user_id, problem_setup_id, kind, source_code, status, created_at, completed_at)
            select @id, u.id, @setup, @kind, @code, @status, @at, @at
            from users u
            where u.sub = @sub;

            insert into submission_results (submission_id, position, test_case_id, status, runtime_ms, memory_kb)
            select @id, 1, tc.id, 'accepted', 25, 3200
            from problem_setup_test_suites link
            join test_cases tc on tc.test_suite_id = link.test_suite_id
            where link.problem_setup_id = @setup
            """,
            new
            {
                id,
                setup = _setup,
                kind,
                code,
                status,
                at,
                sub = player.Sub,
            }
        );

        return id;
    }

    private async Task ExecuteAsync(string sql)
    {
        await using NpgsqlConnection connection = new(postgres.ConnectionString);
        await connection.ExecuteAsync(sql);
    }
}
