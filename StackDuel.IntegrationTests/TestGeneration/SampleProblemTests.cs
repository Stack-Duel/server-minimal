using Dapper;
using Npgsql;
using PostgresMigrator.Migrations;
using StackDuel.DbMigrator;
using StackDuel.Server.Features.TestGeneration;
using StackDuel.Server.Tests.Features.Execution.Programs;

namespace StackDuel.IntegrationTests.TestGeneration;

internal sealed record SampleSolution(Guid Id, string Slug);

internal sealed record StoredTests(string Slug, int Tests, int DistinctTests);

internal sealed record PairCounts(int Tests, int WithOneAnswer);

internal sealed record SuiteContents(Guid Suite, string Tests);

[Collection(IntegrationTestCollection.Name)]
public sealed class SampleProblemTests(PostgresFixture postgres) : IAsyncLifetime
{
    private const int Count = 30;

    private static readonly CancellationToken Token = TestContext.Current.CancellationToken;

    private readonly string _database = $"samples_{Guid.NewGuid():N}";
    private ApiFactory? _factory;

    private string ConnectionString =>
        new NpgsqlConnectionStringBuilder(postgres.ConnectionString) { Database = _database }.ConnectionString;

    public async ValueTask InitializeAsync()
    {
        await using (NpgsqlConnection connection = new(postgres.ConnectionString))
            await connection.ExecuteAsync($"create database {_database}");

        DatabaseUpgrader upgrader = new(ConnectionString, new SilentUpgradeLog());

        foreach (var group in StackDuelMigrator.Scripts.Migrated.Append(StackDuelMigrator.Scripts.Dev))
            Assert.True(upgrader.Upgrade(group).Succeeded);

        _factory = new ApiFactory(postgres) { ConnectionString = ConnectionString };
    }

    public ValueTask DisposeAsync()
    {
        _factory?.Dispose();

        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task EverySampleSolutionMakesTests()
    {
        await using NpgsqlConnection connection = new(ConnectionString);
        var solutions = await connection.QueryAsync<SampleSolution>(
            """
            select r.id, p.slug
            from reference_solutions r
            join problem_versions v on v.id = r.problem_version_id
            join problems p on p.id = v.problem_id
            order by p.slug
            """
        );

        Assert.Equal(
            [
                "add-two-numbers",
                "bounded-stack",
                "goodbye-world",
                "most-expensive-team",
                "reverse-linked-list",
                "running-total",
                "tree-depth",
                "two-sum",
            ],
            solutions.Select(solution => solution.Slug)
        );

        foreach (SampleSolution solution in solutions)
            await RefreshAsync(solution.Id, seed: 1);

        var stored = await connection.QueryAsync<StoredTests>(
            """
            select p.slug, count(*)::int as tests, count(distinct tc.input)::int as distinct_tests
            from generated_test_suites g
            join reference_solutions r on r.id = g.reference_solution_id
            join problem_versions v on v.id = r.problem_version_id
            join problems p on p.id = v.problem_id
            join test_cases tc on tc.test_suite_id = g.test_suite_id
            group by p.slug
            """
        );

        Assert.Equal(solutions.Count(), stored.Count());
        Assert.All(stored, problem => Assert.Equal((Count, Count), (problem.Tests, problem.DistinctTests)));

        Assert.Equal(
            [new PairCounts(Count, Count)],
            await connection.QueryAsync<PairCounts>(
                """
                select
                    count(*)::int as tests,
                    count(*) filter (where pairs.count = 1 and pairs.answer = tc.expected_output)::int as with_one_answer
                from generated_test_suites g
                join reference_solutions r on r.id = g.reference_solution_id
                join test_cases tc on tc.test_suite_id = g.test_suite_id
                cross join lateral (
                    select count(*), jsonb_agg(a.position - 1) || jsonb_agg(b.position - 1) as answer
                    from jsonb_array_elements(tc.input -> 0) with ordinality as a (number, position)
                    join jsonb_array_elements(tc.input -> 0) with ordinality as b (number, position)
                        on a.position < b.position
                        and a.number::int + b.number::int = (tc.input ->> 1)::int
                ) as pairs
                where r.problem_version_id = '9e110001-0000-4000-8000-000000000009'
                """
            )
        );
        Assert.Equal(
            [0],
            await connection.QueryAsync<int>(
                """
                select count(*)::int
                from generated_test_suites g
                join reference_solutions r on r.id = g.reference_solution_id
                join test_cases tc on tc.test_suite_id = g.test_suite_id
                where r.problem_version_id = '9e110001-0000-4000-8000-000000000010'
                  and tc.input #>> '{calls,0,method}' in ('pop', 'peek')
                """
            )
        );
    }

    [Fact]
    public async Task RefreshingReplacesTheTests_AndASeedRepeatsThem()
    {
        await using NpgsqlConnection connection = new(ConnectionString);
        Guid solution = (
            await connection.QueryAsync<Guid>(
                """
                select r.id
                from reference_solutions r
                join problem_versions v on v.id = r.problem_version_id
                join problems p on p.id = v.problem_id
                where p.slug = 'two-sum'
                """
            )
        ).Single();

        Guid[] suites = [];

        foreach (long seed in new long[] { 1, 2, 1 })
            suites = [.. suites, await RefreshAsync(solution, seed)];

        Assert.Equal(
            [suites[2]],
            await connection.QueryAsync<Guid>(
                "select test_suite_id from generated_test_suites where retired_at is null"
            )
        );

        var contents = await connection.QueryAsync<SuiteContents>(
            """
            select
                g.test_suite_id as suite,
                string_agg(concat_ws('=', tc.input, tc.expected_output), ';' order by tc.position) as tests
            from generated_test_suites g
            join test_cases tc on tc.test_suite_id = g.test_suite_id
            group by g.test_suite_id
            """
        );
        var tests = contents.ToDictionary(suite => suite.Suite, suite => suite.Tests);

        Assert.Equal(tests[suites[0]], tests[suites[2]]);
        Assert.NotEqual(tests[suites[0]], tests[suites[1]]);
    }

    private async Task<Guid> RefreshAsync(Guid solution, long seed)
    {
        await using var scope = _factory!.Services.CreateAsyncScope();

        return await scope
            .ServiceProvider.GetRequiredService<TestGenerationService>()
            .RefreshAsync(solution, new LocalEngine(), seed, Count, Token);
    }
}
