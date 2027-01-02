using Dapper;
using Npgsql;
using StackDuel.Server.Features.Problems.Domain.Enums;
using StackDuel.Server.Features.Problems.Domain.ValueObjects;

namespace StackDuel.IntegrationTests.Problems;

internal sealed record SeedProblemVersion(int? Difficulty = null)
{
    public IReadOnlyList<ProblemConstraint> Constraints { get; init; } = [];
}

internal sealed record SeedProblem(string Title)
{
    public string Slug { get; } =
        StackDuel.Server.Features.Problems.Domain.ValueObjects.Slug.FromTitle(new Title(Title)).Value;

    public int Difficulty { get; init; } = 300;

    public ProblemStatus Status { get; init; } = ProblemStatus.Published;

    public IReadOnlyList<string> Tags { get; init; } = [];

    public bool IsDeleted { get; init; }

    public DateTime? CreatedAt { get; init; }

    public DateTime? PublishedAt { get; init; }

    public IReadOnlyList<SeedProblemVersion> Versions { get; init; } = [new SeedProblemVersion()];
}

internal static class ProblemDatabase
{
    public static async Task<Guid> InsertAsync(
        PostgresFixture postgres,
        SeedProblem problem,
        CancellationToken cancellationToken
    )
    {
        Guid id = Guid.CreateVersion7();

        await using NpgsqlConnection connection = new(postgres.ConnectionString);
        await connection.OpenAsync(cancellationToken);

        await connection.ExecuteAsync(
            """
            delete from problems
            where lower(slug) = lower(@slug)
            """,
            new { problem.Slug }
        );

        await connection.ExecuteAsync(
            """
            insert into problems (id, slug, title, question, difficulty, status, created_at, deleted_at)
            values (
                @id,
                @slug,
                @title,
                @question,
                @difficulty,
                @status,
                coalesce(@createdAt, now()),
                case when @isDeleted then now() else null end
            )
            """,
            new
            {
                id,
                problem.Slug,
                problem.Title,
                question = new string('q', 60),
                problem.Difficulty,
                status = (short)problem.Status,
                createdAt = problem.CreatedAt,
                problem.IsDeleted,
            }
        );

        foreach (SeedProblemVersion version in problem.Versions)
            await PublishVersionAsync(connection, id, version, problem.PublishedAt);

        foreach (string tag in problem.Tags)
        {
            Guid tagId = await EnsureTagAsync(connection, tag);

            await connection.ExecuteAsync(
                """
                insert into problem_tags (problem_id, tag_id)
                values (@id, @tagId)
                on conflict do nothing
                """,
                new { id, tagId }
            );
        }

        return id;
    }

    public static async Task PublishVersionAsync(
        PostgresFixture postgres,
        Guid problemId,
        CancellationToken cancellationToken
    )
    {
        await using NpgsqlConnection connection = new(postgres.ConnectionString);
        await connection.OpenAsync(cancellationToken);

        await PublishVersionAsync(connection, problemId, new SeedProblemVersion(), null);
    }

    private static async Task PublishVersionAsync(
        NpgsqlConnection connection,
        Guid problemId,
        SeedProblemVersion version,
        DateTime? publishedAt
    )
    {
        Guid versionId = Guid.CreateVersion7();

        await connection.ExecuteAsync(
            """
            update problem_versions
            set superseded_at = now()
            where problem_id = @problemId
              and superseded_at is null
            """,
            new { problemId }
        );

        await connection.ExecuteAsync(
            """
            insert into problem_versions (id, problem_id, version_number, question, difficulty)
            select
                @versionId,
                @problemId,
                coalesce(max(v.version_number), 0) + 1,
                p.question,
                coalesce(@difficulty, p.difficulty)
            from problems p
            left join problem_versions v on v.problem_id = p.id
            where p.id = @problemId
            group by p.question, p.difficulty
            """,
            new
            {
                versionId,
                problemId,
                version.Difficulty,
            }
        );

        foreach ((int index, ProblemConstraint constraint) in version.Constraints.Index())
        {
            await connection.ExecuteAsync(
                """
                insert into problem_constraints (
                    problem_version_id, position, kind, subject, minimum, maximum, characters, description,
                    minimum_subject, maximum_subject, direction, choices
                )
                values (
                    @versionId, @position, @kind, @subject, @minimum, @maximum, @characters, @description,
                    @minimumSubject, @maximumSubject, @direction, @choices::jsonb
                )
                """,
                new
                {
                    versionId,
                    position = index + 1,
                    constraint.Kind,
                    constraint.Subject,
                    constraint.Minimum,
                    constraint.Maximum,
                    constraint.Characters,
                    constraint.Description,
                    constraint.MinimumSubject,
                    constraint.MaximumSubject,
                    constraint.Direction,
                    constraint.Choices,
                }
            );
        }

        await connection.ExecuteAsync(
            """
            update problems
            set has_unpublished_changes = false,
                published_at = coalesce(@publishedAt, published_at, now())
            where id = @problemId
            """,
            new { problemId, publishedAt }
        );
    }

    public static async Task EditDraftAsync(
        PostgresFixture postgres,
        Guid problemId,
        string question,
        int difficulty,
        CancellationToken cancellationToken
    )
    {
        await using NpgsqlConnection connection = new(postgres.ConnectionString);
        await connection.OpenAsync(cancellationToken);

        await connection.ExecuteAsync(
            """
            update problems
            set question = @question, difficulty = @difficulty, has_unpublished_changes = true
            where id = @problemId
            """,
            new
            {
                problemId,
                question,
                difficulty,
            }
        );
    }

    public static async Task<int> CountVersionsAsync(
        PostgresFixture postgres,
        Guid problemId,
        CancellationToken cancellationToken
    )
    {
        await using NpgsqlConnection connection = new(postgres.ConnectionString);
        await connection.OpenAsync(cancellationToken);

        return await connection.QuerySingleAsync<int>(
            """
            select count(*)
            from problem_versions
            where problem_id = @problemId
            """,
            new { problemId }
        );
    }

    public static async Task<Guid> EnsureTagAsync(
        PostgresFixture postgres,
        string name,
        CancellationToken cancellationToken
    )
    {
        await using NpgsqlConnection connection = new(postgres.ConnectionString);
        await connection.OpenAsync(cancellationToken);

        return await EnsureTagAsync(connection, name);
    }

    private static async Task<Guid> EnsureTagAsync(NpgsqlConnection connection, string name)
    {
        Guid? existing = await connection.QuerySingleOrDefaultAsync<Guid?>(
            """
            select id
            from tags
            where lower(name) = lower(@name)
            """,
            new { name }
        );

        if (existing is not null)
            return existing.Value;

        Guid id = Guid.CreateVersion7();

        await connection.ExecuteAsync(
            """
            insert into tags (id, name)
            values (@id, @name)
            """,
            new { id, name }
        );

        return id;
    }
}
