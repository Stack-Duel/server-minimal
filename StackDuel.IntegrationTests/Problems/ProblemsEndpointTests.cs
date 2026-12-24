using System.Net;
using System.Net.Http.Json;
using StackDuel.Server.Features.Problems.Contracts;
using StackDuel.Server.Features.Problems.Domain.Enums;
using StackDuel.Server.Platform.Pagination;

namespace StackDuel.IntegrationTests.Problems;

[Collection(IntegrationTestCollection.Name)]
public sealed class ProblemsEndpointTests(PostgresFixture postgres) : IDisposable
{
    private readonly ApiFactory _factory = new(postgres);
    private static readonly CancellationToken Token = TestContext.Current.CancellationToken;

    [Fact]
    public async Task ReturnsPublishedProblems_WithTagsAndDifficultyTier()
    {
        await ProblemDatabase.InsertAsync(
            postgres,
            new SeedProblem("Two Sum Listing")
            {
                Difficulty = 150,
                Tags = ["arrays", "hash-map"],
            },
            Token
        );
        using var client = _factory.AnonymousClient();

        var page = await GetPageAsync(client, "search=two-sum-listing");

        ProblemListItem problem = Assert.Single(page.Results);
        Assert.Equal("two-sum-listing", problem.Slug);
        Assert.Equal("Two Sum Listing", problem.Title);
        Assert.Equal(150, problem.Difficulty);
        Assert.Equal(DifficultyTier.Beginner, problem.DifficultyTier);
        Assert.Equal(["arrays", "hash-map"], problem.Tags);
    }

    [Fact]
    public async Task ReturnsNoTags_WhenTheProblemHasNone()
    {
        await ProblemDatabase.InsertAsync(postgres, new SeedProblem("Untagged Problem"), Token);
        using var client = _factory.AnonymousClient();

        var page = await GetPageAsync(client, "search=untagged-problem");

        Assert.Empty(Assert.Single(page.Results).Tags);
    }

    [Fact]
    public async Task ServesTheNewestVersion_AndKeepsTheOlderOnes()
    {
        Guid problemId = await ProblemDatabase.InsertAsync(
            postgres,
            new SeedProblem("Republished Problem")
            {
                Difficulty = 100,
                Versions = [new SeedProblemVersion(Difficulty: 100), new SeedProblemVersion(Difficulty: 1500)],
            },
            Token
        );
        using var client = _factory.AnonymousClient();

        var page = await GetPageAsync(client, "search=republished-problem");

        ProblemListItem problem = Assert.Single(page.Results);
        Assert.Equal(1500, problem.Difficulty);
        Assert.Equal(DifficultyTier.Advanced, problem.DifficultyTier);
        Assert.Equal(2, problem.VersionNumber);
        Assert.Equal(2, await ProblemDatabase.CountVersionsAsync(postgres, problemId, Token));
    }

    [Fact]
    public async Task ExcludesProblemsWithNoPublishedVersion()
    {
        await ProblemDatabase.InsertAsync(
            postgres,
            new SeedProblem("Unversioned Problem") { Versions = [] },
            Token
        );
        using var client = _factory.AnonymousClient();

        var page = await GetPageAsync(client, "search=unversioned-problem");

        Assert.Empty(page.Results);
    }

    [Fact]
    public async Task ExcludesProblemsThatAreNotPublished()
    {
        await ProblemDatabase.InsertAsync(
            postgres,
            new SeedProblem("Hidden Draft") { Status = ProblemStatus.Draft },
            Token
        );
        await ProblemDatabase.InsertAsync(
            postgres,
            new SeedProblem("Hidden Archived") { Status = ProblemStatus.Archived },
            Token
        );
        using var client = _factory.AnonymousClient();

        var page = await GetPageAsync(client, "search=hidden-");

        Assert.Empty(page.Results);
        Assert.Equal(0, page.Total);
    }

    [Fact]
    public async Task ExcludesDeletedProblems()
    {
        await ProblemDatabase.InsertAsync(
            postgres,
            new SeedProblem("Soft Deleted Problem") { IsDeleted = true },
            Token
        );
        using var client = _factory.AnonymousClient();

        var page = await GetPageAsync(client, "search=soft-deleted-problem");

        Assert.Empty(page.Results);
    }

    [Fact]
    public async Task MatchesTheSearchTermAgainstTitlesCaseInsensitively()
    {
        await ProblemDatabase.InsertAsync(
            postgres,
            new SeedProblem("Binary Search Tree Walk"),
            Token
        );
        using var client = _factory.AnonymousClient();

        var page = await GetPageAsync(client, "search=BINARY SEARCH TREE WALK");

        Assert.Equal("binary-search-tree-walk", Assert.Single(page.Results).Slug);
    }

    [Fact]
    public async Task PagesThroughResults_NewestFirst()
    {
        DateTime baseline = new(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        for (int index = 0; index < 3; index++)
        {
            await ProblemDatabase.InsertAsync(
                postgres,
                new SeedProblem($"Paged Slice {index}")
                {
                    CreatedAt = baseline.AddDays(index),
                    PublishedAt = baseline.AddDays(index),
                },
                Token
            );
        }

        using var client = _factory.AnonymousClient();

        var firstPage = await GetPageAsync(client, "search=paged-slice&page=1&size=2");
        var secondPage = await GetPageAsync(client, "search=paged-slice&page=2&size=2");

        Assert.Equal(3, firstPage.Total);
        Assert.Equal(2, firstPage.TotalPages);
        Assert.False(firstPage.HasPrevious);
        Assert.True(firstPage.HasNext);
        Assert.Equal(["paged-slice-2", "paged-slice-1"], firstPage.Results.Select(problem => problem.Slug));

        Assert.Equal(["paged-slice-0"], secondPage.Results.Select(problem => problem.Slug));
        Assert.True(secondPage.HasPrevious);
        Assert.False(secondPage.HasNext);
    }

    [Fact]
    public async Task ClampsThePageSizeToTheAllowedMaximum()
    {
        using var client = _factory.AnonymousClient();

        var page = await GetPageAsync(client, "size=5000");

        Assert.Equal(PageRequest.MaxSize, page.Size);
    }

    [Fact]
    public async Task ExcludesProblemsPublishedAfterTheTimestamp()
    {
        DateTime cutoff = new(2025, 6, 1, 0, 0, 0, DateTimeKind.Utc);

        await ProblemDatabase.InsertAsync(
            postgres,
            new SeedProblem("Snapshot Before")
            {
                CreatedAt = cutoff.AddDays(-10),
                PublishedAt = cutoff.AddDays(-1),
            },
            Token
        );
        await ProblemDatabase.InsertAsync(
            postgres,
            new SeedProblem("Snapshot After")
            {
                CreatedAt = cutoff.AddDays(-10),
                PublishedAt = cutoff.AddDays(1),
            },
            Token
        );
        using var client = _factory.AnonymousClient();

        var page = await GetPageAsync(client, $"search=snapshot-&timestamp={cutoff:O}");

        Assert.Equal("snapshot-before", Assert.Single(page.Results).Slug);
    }

    [Fact]
    public async Task OrdersByPublicationRatherThanCreation()
    {
        DateTime baseline = new(2025, 4, 1, 0, 0, 0, DateTimeKind.Utc);

        await ProblemDatabase.InsertAsync(
            postgres,
            new SeedProblem("Authored First")
            {
                CreatedAt = baseline,
                PublishedAt = baseline.AddDays(30),
            },
            Token
        );
        await ProblemDatabase.InsertAsync(
            postgres,
            new SeedProblem("Authored Second")
            {
                CreatedAt = baseline.AddDays(10),
                PublishedAt = baseline.AddDays(11),
            },
            Token
        );
        using var client = _factory.AnonymousClient();

        var page = await GetPageAsync(client, "search=authored-&orderBy=Newest");

        Assert.Equal(["authored-first", "authored-second"], page.Results.Select(problem => problem.Slug));
    }

    [Fact]
    public async Task FiltersByAnyOfTheGivenTags()
    {
        await ProblemDatabase.InsertAsync(
            postgres,
            new SeedProblem("Tagged Graphs") { Tags = ["graphs", "bfs"] },
            Token
        );
        await ProblemDatabase.InsertAsync(
            postgres,
            new SeedProblem("Tagged Strings") { Tags = ["strings"] },
            Token
        );
        await ProblemDatabase.InsertAsync(postgres, new SeedProblem("Tagged None"), Token);
        using var client = _factory.AnonymousClient();

        var page = await GetPageAsync(client, "search=tagged-&tags=graphs&tags=strings&orderBy=TitleAscending");

        Assert.Equal(["tagged-graphs", "tagged-strings"], page.Results.Select(problem => problem.Slug));
    }

    [Fact]
    public async Task SharesOneTagAcrossManyProblems()
    {
        Guid tagId = await ProblemDatabase.EnsureTagAsync(postgres, "recursion", Token);

        await ProblemDatabase.InsertAsync(
            postgres,
            new SeedProblem("Shared Tag First") { Tags = ["recursion", "trees"] },
            Token
        );
        await ProblemDatabase.InsertAsync(
            postgres,
            new SeedProblem("Shared Tag Second") { Tags = ["recursion"] },
            Token
        );
        using var client = _factory.AnonymousClient();

        var page = await GetPageAsync(client, "search=shared-tag-&tags=RECURSION&orderBy=TitleAscending");

        Assert.Equal(["shared-tag-first", "shared-tag-second"], page.Results.Select(problem => problem.Slug));
        Assert.Equal(["recursion", "trees"], page.Results[0].Tags);
        Assert.Equal(["recursion"], page.Results[1].Tags);
        Assert.Equal(tagId, await ProblemDatabase.EnsureTagAsync(postgres, "Recursion", Token));
    }

    [Fact]
    public async Task RequiresEveryTag_WhenMatchAllTagsIsSet()
    {
        await ProblemDatabase.InsertAsync(
            postgres,
            new SeedProblem("All Tags Both") { Tags = ["graphs", "dynamic_programming"] },
            Token
        );
        await ProblemDatabase.InsertAsync(
            postgres,
            new SeedProblem("All Tags One") { Tags = ["graphs"] },
            Token
        );
        using var client = _factory.AnonymousClient();

        var anyOf = await GetPageAsync(client, "search=all-tags&tags=graphs&tags=dynamic_programming");
        var allOf = await GetPageAsync(
            client,
            "search=all-tags&tags=graphs&tags=dynamic_programming&matchAllTags=true"
        );

        Assert.Equal(2, anyOf.Total);
        Assert.Equal("all-tags-both", Assert.Single(allOf.Results).Slug);
    }

    [Fact]
    public async Task RemovesProblemsCarryingAnExcludedTag()
    {
        await ProblemDatabase.InsertAsync(
            postgres,
            new SeedProblem("Excluded Keeper") { Tags = ["arrays"] },
            Token
        );
        await ProblemDatabase.InsertAsync(
            postgres,
            new SeedProblem("Excluded Dropped") { Tags = ["arrays", "regex"] },
            Token
        );
        using var client = _factory.AnonymousClient();

        var page = await GetPageAsync(client, "search=excluded-&tags=arrays&excludeTags=regex");

        Assert.Equal("excluded-keeper", Assert.Single(page.Results).Slug);
    }

    [Fact]
    public async Task RejectsATagThatIsBothRequiredAndExcluded()
    {
        using var client = _factory.AnonymousClient();

        var response = await client.GetAsync("/api/v1/problems?tags=arrays&excludeTags=ARRAYS", Token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task FiltersByTheDifficultyRange()
    {
        await ProblemDatabase.InsertAsync(
            postgres,
            new SeedProblem("Range Low") { Difficulty = 100 },
            Token
        );
        await ProblemDatabase.InsertAsync(
            postgres,
            new SeedProblem("Range Middle") { Difficulty = 600 },
            Token
        );
        await ProblemDatabase.InsertAsync(
            postgres,
            new SeedProblem("Range High") { Difficulty = 2500 },
            Token
        );
        using var client = _factory.AnonymousClient();

        var page = await GetPageAsync(client, "search=range-&minDifficulty=500&maxDifficulty=1000");

        Assert.Equal("range-middle", Assert.Single(page.Results).Slug);
    }

    [Fact]
    public async Task FiltersByDifficultyTier()
    {
        await ProblemDatabase.InsertAsync(
            postgres,
            new SeedProblem("Tier Beginner") { Difficulty = 50 },
            Token
        );
        await ProblemDatabase.InsertAsync(
            postgres,
            new SeedProblem("Tier Advanced") { Difficulty = 1500 },
            Token
        );
        await ProblemDatabase.InsertAsync(
            postgres,
            new SeedProblem("Tier Expert") { Difficulty = 3000 },
            Token
        );
        using var client = _factory.AnonymousClient();

        var page = await GetPageAsync(client, "search=tier-&tier=beginner&tier=EXPERT&orderBy=DifficultyAscending");

        Assert.Equal(["tier-beginner", "tier-expert"], page.Results.Select(problem => problem.Slug));
    }

    [Theory]
    [InlineData("TitleAscending", new[] { "sorted-a", "sorted-b", "sorted-c" })]
    [InlineData("titledescending", new[] { "sorted-c", "sorted-b", "sorted-a" })]
    [InlineData("DifficultyAscending", new[] { "sorted-c", "sorted-a", "sorted-b" })]
    [InlineData("DifficultyDescending", new[] { "sorted-b", "sorted-a", "sorted-c" })]
    [InlineData("Oldest", new[] { "sorted-a", "sorted-b", "sorted-c" })]
    [InlineData("Newest", new[] { "sorted-c", "sorted-b", "sorted-a" })]
    public async Task OrdersByTheRequestedKey(string orderBy, string[] expected)
    {
        DateTime baseline = new(2025, 2, 1, 0, 0, 0, DateTimeKind.Utc);

        await ProblemDatabase.InsertAsync(
            postgres,
            new SeedProblem("Sorted A") { Difficulty = 500, CreatedAt = baseline },
            Token
        );
        await ProblemDatabase.InsertAsync(
            postgres,
            new SeedProblem("Sorted B") { Difficulty = 900, CreatedAt = baseline.AddDays(1) },
            Token
        );
        await ProblemDatabase.InsertAsync(
            postgres,
            new SeedProblem("Sorted C") { Difficulty = 100, CreatedAt = baseline.AddDays(2) },
            Token
        );
        using var client = _factory.AnonymousClient();

        var page = await GetPageAsync(client, $"search=sorted-&orderBy={orderBy}");

        Assert.Equal(expected, page.Results.Select(problem => problem.Slug));
    }

    [Fact]
    public async Task RejectsAnUnknownSortOrder()
    {
        using var client = _factory.AnonymousClient();

        var response = await client.GetAsync("/api/v1/problems?orderBy=sideways", Token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task RejectsAnUnknownDifficultyTier()
    {
        using var client = _factory.AnonymousClient();

        var response = await client.GetAsync("/api/v1/problems?tier=impossible", Token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task RejectsAnInvertedDifficultyRange()
    {
        using var client = _factory.AnonymousClient();

        var response = await client.GetAsync("/api/v1/problems?minDifficulty=900&maxDifficulty=100", Token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task RejectsADifficultyOutsideTheAllowedRange()
    {
        using var client = _factory.AnonymousClient();

        var response = await client.GetAsync("/api/v1/problems?maxDifficulty=99999", Token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData("%")]
    [InlineData("_")]
    [InlineData("%%%")]
    [InlineData("a_c")]
    public async Task TreatsLikeMetacharactersAsLiteralText(string search)
    {
        await ProblemDatabase.InsertAsync(postgres, new SeedProblem("Literal Match Probe"), Token);
        using var client = _factory.AnonymousClient();

        var page = await GetPageAsync(client, $"search={Uri.EscapeDataString(search)}");

        Assert.Empty(page.Results);
        Assert.Equal(0, page.Total);
    }

    [Fact]
    public async Task ReturnsAnEmptyPage_WhenAPageIsFarPastTheEnd()
    {
        using var client = _factory.AnonymousClient();

        var page = await GetPageAsync(client, "page=2000000000&size=200");

        Assert.Empty(page.Results);
        Assert.Equal(PageRequest.MaxPage, page.Page);
    }

    [Fact]
    public async Task ReturnsAnEmptyPage_WhenNothingMatches()
    {
        using var client = _factory.AnonymousClient();

        var page = await GetPageAsync(client, "search=no-such-problem-anywhere");

        Assert.Empty(page.Results);
        Assert.Equal(0, page.Total);
        Assert.Equal(0, page.TotalPages);
    }

    private static async Task<PageResult<ProblemListItem>> GetPageAsync(HttpClient client, string query)
    {
        var response = await client.GetAsync($"/api/v1/problems?{query}", Token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        return (await response.Content.ReadFromJsonAsync<PageResult<ProblemListItem>>(Token))!;
    }

    public void Dispose() => _factory.Dispose();
}
