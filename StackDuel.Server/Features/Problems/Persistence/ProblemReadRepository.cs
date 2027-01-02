using Dapper;
using StackDuel.Server.Features.Problems.Contracts;
using StackDuel.Server.Features.Problems.Domain.Enums;
using StackDuel.Server.Features.Problems.Domain.ValueObjects;
using StackDuel.Server.Platform.Pagination;
using StackDuel.Server.Platform.Persistence;

namespace StackDuel.Server.Features.Problems.Persistence;

internal sealed record ProblemListRow(
    Guid Id,
    string Slug,
    string Title,
    int Difficulty,
    int VersionNumber,
    IReadOnlyList<string> Tags
);

internal sealed record ProblemPage(IReadOnlyList<ProblemListRow> Rows, int Total);

internal sealed record ProblemRow(Guid Id, string Slug, string Title, int Difficulty, int VersionNumber);

internal sealed record ProblemDetailRow(
    Guid Id,
    Guid VersionId,
    string Slug,
    string Title,
    string Question,
    int Difficulty,
    int VersionNumber
);

internal sealed record ProblemTagRow(Guid ProblemId, string Name);

internal sealed class ProblemReadRepository(IDbSession session)
{
    private const string PublishedFilter = """
        from problems p
        join problem_versions v on v.problem_id = p.id and v.superseded_at is null
        where p.status = @status
          and p.deleted_at is null
          and p.published_at is not null
          and p.published_at <= @timestamp
          and (@term is null or p.title ilike @term escape '\' or p.slug ilike @term escape '\')
          and (@minDifficulty is null or v.difficulty >= @minDifficulty)
          and (@maxDifficulty is null or v.difficulty <= @maxDifficulty)
          and (
              cardinality(@tags) = 0
              or (
                  select count(*)
                  from problem_tags pt
                  join tags t on t.id = pt.tag_id
                  where pt.problem_id = p.id
                    and t.name = any(@tags)
              ) >= case when @matchAllTags then cardinality(@tags) else 1 end
          )
          and (
              cardinality(@excludeTags) = 0
              or not exists (
                  select 1
                  from problem_tags pt
                  join tags t on t.id = pt.tag_id
                  where pt.problem_id = p.id
                    and t.name = any(@excludeTags)
              )
          )
          and (
              cardinality(@tierMinimums) = 0
              or exists (
                  select 1
                  from unnest(@tierMinimums, @tierMaximums) as band(lowest, highest)
                  where v.difficulty between band.lowest and band.highest
              )
          )
        """;

    private const string CountSql = $"""
        select count(*)
        {PublishedFilter}
        """;

    private const string PageSql = $"""
        select p.id, p.slug, p.title, v.difficulty, v.version_number
        {PublishedFilter}
        order by
            case when @sortOrder = 0 then p.published_at end desc,
            case when @sortOrder = 1 then p.published_at end asc,
            case when @sortOrder = 2 then p.title end asc,
            case when @sortOrder = 3 then p.title end desc,
            case when @sortOrder = 4 then v.difficulty end asc,
            case when @sortOrder = 5 then v.difficulty end desc,
            p.id
        limit @limit offset @offset
        """;

    private const string TagsSql = """
        select pt.problem_id, t.name
        from problem_tags pt
        join tags t on t.id = pt.tag_id
        where pt.problem_id = any(@problemIds)
        order by t.name
        """;

    internal static string EscapeLikePattern(string term) =>
        term.Replace(@"\", @"\\", StringComparison.Ordinal)
            .Replace("%", @"\%", StringComparison.Ordinal)
            .Replace("_", @"\_", StringComparison.Ordinal);

    public async Task<ProblemDetailRow?> FindPublishedBySlugAsync(string slug, CancellationToken cancellationToken)
    {
        var connection = await session.GetConnectionAsync(cancellationToken);

        return await connection.QuerySingleOrDefaultAsync<ProblemDetailRow>(
            """
            select p.id, v.id as version_id, p.slug, p.title, v.question, v.difficulty, v.version_number
            from problems p
            join problem_versions v on v.problem_id = p.id and v.superseded_at is null
            where lower(p.slug) = lower(@slug)
              and p.status = @status
              and p.deleted_at is null
              and p.published_at <= now()
            """,
            new { slug, status = (short)ProblemStatus.Published },
            session.Transaction
        );
    }

    public async Task<IReadOnlyList<ProblemConstraint>> GetConstraintsAsync(
        Guid problemVersionId,
        CancellationToken cancellationToken
    )
    {
        var connection = await session.GetConnectionAsync(cancellationToken);

        var constraints = await connection.QueryAsync<ProblemConstraint>(
            """
            select
                kind,
                subject,
                minimum,
                maximum,
                characters,
                description,
                minimum_subject,
                maximum_subject,
                direction,
                choices::text as choices
            from problem_constraints
            where problem_version_id = @problemVersionId
            order by position
            """,
            new { problemVersionId },
            session.Transaction
        );

        return [.. constraints];
    }

    public async Task<IReadOnlyList<string>> GetTagNamesAsync(Guid problemId, CancellationToken cancellationToken)
    {
        var connection = await session.GetConnectionAsync(cancellationToken);
        Guid[] problemIds = [problemId];

        var rows = await connection.QueryAsync<ProblemTagRow>(TagsSql, new { problemIds }, session.Transaction);

        return [.. rows.Select(row => row.Name)];
    }

    public async Task<ProblemPage> GetPublishedPageAsync(
        PageRequest page,
        ProblemFilter filter,
        CancellationToken cancellationToken
    )
    {
        var connection = await session.GetConnectionAsync(cancellationToken);
        string? term = filter.SearchTerm is null ? null : $"%{EscapeLikePattern(filter.SearchTerm)}%";
        var criteria = new
        {
            status = (short)ProblemStatus.Published,
            timestamp = page.Timestamp,
            term,
            minDifficulty = filter.MinDifficulty,
            maxDifficulty = filter.MaxDifficulty,
            tags = (string[])[.. filter.TagNames.Select(tag => tag.ToLowerInvariant())],
            matchAllTags = filter.MatchAllTags,
            excludeTags = (string[])[.. filter.ExcludedTagNames.Select(tag => tag.ToLowerInvariant())],
            tierMinimums = (int[])[.. filter.TierBands.Select(DifficultyBand.MinimumFor)],
            tierMaximums = (int[])[.. filter.TierBands.Select(DifficultyBand.MaximumFor)],
            sortOrder = (int)filter.SortOrder,
            limit = page.Size,
            offset = page.Offset,
        };

        int total = await connection.QuerySingleAsync<int>(CountSql, criteria, session.Transaction);

        if (total == 0)
            return new ProblemPage([], 0);

        var rows = await connection.QueryAsync<ProblemRow>(PageSql, criteria, session.Transaction);

        List<ProblemRow> pageRows = [.. rows];

        if (pageRows.Count == 0)
            return new ProblemPage([], total);

        Guid[] problemIds = [.. pageRows.Select(row => row.Id)];

        var tagRows = await connection.QueryAsync<ProblemTagRow>(TagsSql, new { problemIds }, session.Transaction);

        Dictionary<Guid, List<string>> tagsByProblemId = [];

        foreach (ProblemTagRow tag in tagRows)
        {
            if (!tagsByProblemId.TryGetValue(tag.ProblemId, out List<string>? names))
            {
                names = [];
                tagsByProblemId[tag.ProblemId] = names;
            }

            names.Add(tag.Name);
        }

        return new ProblemPage(
            [
                .. pageRows.Select(row => new ProblemListRow(
                    row.Id,
                    row.Slug,
                    row.Title,
                    row.Difficulty,
                    row.VersionNumber,
                    tagsByProblemId.GetValueOrDefault(row.Id) ?? []
                )),
            ],
            total
        );
    }
}
