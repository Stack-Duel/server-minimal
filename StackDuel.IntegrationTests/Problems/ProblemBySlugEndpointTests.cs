using System.Net;
using Npgsql;
using StackDuel.Server.Features.Problems.Contracts;
using StackDuel.Server.Features.Problems.Domain.Enums;
using StackDuel.Server.Features.Problems.Domain.ValueObjects;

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
    public async Task DescribesTheConstraintsOfTheCurrentVersion_InOrder()
    {
        await ProblemDatabase.InsertAsync(
            postgres,
            new SeedProblem("Slug Constraints")
            {
                Versions =
                [
                    new SeedProblemVersion { Constraints = [new("value", "old", 1, 2, null, null)] },
                    new SeedProblemVersion
                    {
                        Constraints =
                        [
                            new("length", "nums", 2, 50, null, null),
                            new("value", "nums[i]", -1000, 1000, null, null),
                            new("rule", null, null, null, null, "Exactly one valid pair exists."),
                            new("value", "k", 1, null, null, null, MaximumSubject: "nums.length"),
                            new("order", "nums", null, null, null, null, Direction: "descending"),
                            new("unique", "nums", null, null, null, null),
                            new("choices", "mode", null, null, null, null, Choices: "[\"up\", \"down\"]"),
                        ],
                    },
                ],
            },
            Token
        );
        using var client = _factory.AnonymousClient();

        var problem = await client.GetFromJsonAsync<ProblemDetail>("/api/v1/problems/slug-constraints", Token);

        Assert.Equal(
            [
                "`2 <= nums.length <= 50`",
                "`-1000 <= nums[i] <= 1000`",
                "Exactly one valid pair exists.",
                "`1 <= k <= nums.length`",
                "`nums` is sorted in descending order.",
                "All values in `nums` are unique.",
                "`mode` is `up` or `down`.",
            ],
            problem!.Constraints
        );
    }

    [Theory]
    [InlineData("value", "nums[i]", 5d, 1d, null, null)]
    [InlineData("value", "nums[i]", 1d, null, null, null)]
    [InlineData("value", "not a name", 1d, 5d, null, null)]
    [InlineData("length", "nums", -1d, 5d, null, null)]
    [InlineData("length", "nums", 1d, 2.5, null, null)]
    [InlineData("depth", "Employee", null, 0d, null, null)]
    [InlineData("characters", "word", null, null, "emoji", null)]
    [InlineData("rule", null, null, null, null, " ")]
    [InlineData("unknown", "nums", 1d, 5d, null, null)]
    public async Task RefusesAConstraintThatMakesNoSense(
        string kind,
        string? subject,
        double? minimum,
        double? maximum,
        string? characters,
        string? description
    )
    {
        ProblemConstraint constraint = new(
            kind,
            subject,
            (decimal?)minimum,
            (decimal?)maximum,
            characters,
            description
        );

        var exception = await Assert.ThrowsAsync<PostgresException>(() =>
            ProblemDatabase.InsertAsync(
                postgres,
                new SeedProblem("Slug Bad Constraint") { Versions = [new() { Constraints = [constraint] }] },
                Token
            )
        );

        Assert.Equal(PostgresErrorCodes.CheckViolation, exception.SqlState);
    }

    [Theory]
    [InlineData("order", null, null, null)]
    [InlineData("order", null, "sideways", null)]
    [InlineData("unique", null, "ascending", null)]
    [InlineData("unique", "nums.length", null, null)]
    [InlineData("nodes", "nums.length", null, null)]
    [InlineData("value", "not a name", null, null)]
    [InlineData("choices", null, null, null)]
    [InlineData("choices", null, null, "[]")]
    [InlineData("choices", null, null, "[[1]]")]
    public async Task RefusesARuleThatMakesNoSense(
        string kind,
        string? boundSubject,
        string? direction,
        string? choices
    )
    {
        ProblemConstraint constraint = new(
            kind,
            "nums",
            null,
            null,
            null,
            null,
            boundSubject,
            boundSubject,
            direction,
            choices
        );

        var exception = await Assert.ThrowsAsync<PostgresException>(() =>
            ProblemDatabase.InsertAsync(
                postgres,
                new SeedProblem("Slug Bad Rule") { Versions = [new() { Constraints = [constraint] }] },
                Token
            )
        );

        Assert.Equal(PostgresErrorCodes.CheckViolation, exception.SqlState);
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
