using System.Net;
using System.Net.Http.Json;
using StackDuel.Server.Features.Problems.Contracts;
using StackDuel.Server.Features.Problems.Domain.Enums;

namespace StackDuel.IntegrationTests.Problems;

[Collection(IntegrationTestCollection.Name)]
public sealed class ProblemBySlugEndpointTests(PostgresFixture postgres) : IDisposable
{
    private readonly ApiFactory _factory = new(postgres);
    private static readonly CancellationToken Token = TestContext.Current.CancellationToken;

    [Fact]
    public async Task ReturnsThePublishedProblem_MatchingTheSlugCaseInsensitively()
    {
        await ProblemDatabase.InsertAsync(
            postgres,
            new SeedProblem("Slug Lookup Hit") { Difficulty = 150, Tags = ["strings", "arrays"] },
            Token
        );
        using var client = _factory.AnonymousClient();

        var problem = await client.GetFromJsonAsync<ProblemDetail>("/api/v1/problems/SLUG-Lookup-Hit", Token);

        Assert.Equal("slug-lookup-hit", problem!.Slug);
        Assert.Equal("Slug Lookup Hit", problem.Title);
        Assert.Equal(new string('q', 60), problem.Question);
        Assert.Equal(150, problem.Difficulty);
        Assert.Equal(DifficultyTier.Beginner, problem.DifficultyTier);
        Assert.Equal(1, problem.VersionNumber);
        Assert.Equal(["arrays", "strings"], problem.Tags);
    }

    [Fact]
    public async Task ReturnsTheDifficultyTierByName()
    {
        await ProblemDatabase.InsertAsync(postgres, new SeedProblem("Slug Tier Name") { Difficulty = 300 }, Token);
        using var client = _factory.AnonymousClient();

        string body = await client.GetStringAsync("/api/v1/problems/slug-tier-name", Token);

        Assert.Contains("\"difficultyTier\":\"Easy\"", body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ServesTheCurrentVersion_NotUnpublishedEdits()
    {
        Guid id = await ProblemDatabase.InsertAsync(
            postgres,
            new SeedProblem("Slug Lookup Edited")
            {
                Versions = [new SeedProblemVersion(Difficulty: 100), new SeedProblemVersion(Difficulty: 1500)],
            },
            Token
        );
        await ProblemDatabase.EditDraftAsync(postgres, id, "An edit nobody has published yet.", 3000, Token);
        using var client = _factory.AnonymousClient();

        var problem = await client.GetFromJsonAsync<ProblemDetail>("/api/v1/problems/slug-lookup-edited", Token);

        Assert.Equal(2, problem!.VersionNumber);
        Assert.Equal(1500, problem.Difficulty);
        Assert.Equal(new string('q', 60), problem.Question);
        Assert.Empty(problem.Tags);
    }

    [Fact]
    public async Task ReturnsNotFound_WhenTheProblemIsNotVisible()
    {
        SeedProblem[] hidden =
        [
            new("Slug Hidden Draft") { Status = ProblemStatus.Draft },
            new("Slug Hidden Archived") { Status = ProblemStatus.Archived },
            new("Slug Hidden Deleted") { IsDeleted = true },
            new("Slug Hidden Unversioned") { Versions = [] },
            new("Slug Hidden Scheduled") { PublishedAt = DateTime.UtcNow.AddDays(1) },
        ];
        using var client = _factory.AnonymousClient();

        foreach (SeedProblem problem in hidden)
        {
            await ProblemDatabase.InsertAsync(postgres, problem, Token);

            var response = await client.GetAsync($"/api/v1/problems/{problem.Slug}", Token);

            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        }
    }

    [Fact]
    public async Task ReturnsNotFound_WhenNoSuchProblemExists()
    {
        using var client = _factory.AnonymousClient();

        var response = await client.GetAsync("/api/v1/problems/no-such-problem", Token);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    public void Dispose() => _factory.Dispose();
}
