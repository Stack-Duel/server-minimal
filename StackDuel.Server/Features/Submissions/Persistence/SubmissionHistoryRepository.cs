using System.Globalization;
using Dapper;
using StackDuel.Server.Features.Problems.Domain.Enums;
using StackDuel.Server.Features.Submissions.Contracts;
using StackDuel.Server.Features.Submissions.Domain.Enums;
using StackDuel.Server.Features.Submissions.Operations.GetPlayerSubmissionDays;
using StackDuel.Server.Features.Submissions.Operations.GetPlayerSubmissions;
using StackDuel.Server.Features.Submissions.Operations.GetProblemSubmissions;
using StackDuel.Server.Platform.Pagination;
using StackDuel.Server.Platform.Persistence;

namespace StackDuel.Server.Features.Submissions.Persistence;

internal sealed record ProblemSubmissionRow(
    Guid Id,
    string Username,
    string Status,
    string Language,
    string LanguageVersion,
    string SourceCode,
    int? RuntimeMs,
    int? MemoryKb,
    DateTime CreatedAt
);

internal sealed record PlayerSubmissionRow(
    Guid Id,
    string ProblemSlug,
    string ProblemTitle,
    string Status,
    string Language,
    string LanguageVersion,
    DateTime CreatedAt
);

internal sealed record SubmissionDayRow(string Date, int Count);

internal sealed class SubmissionHistoryRepository(IDbSession session)
{
    private const int DaysShown = 365;

    private const string VisibleSubmissionsSql = """
        from submissions s
        join users u on u.id = s.user_id
        join problem_setups setup on setup.id = s.problem_setup_id
        join problem_versions pv on pv.id = setup.problem_version_id
        join problems p on p.id = pv.problem_id
        where s.kind = 'submit'
          and p.status = @published
          and (not u.is_private or u.sub = @sub)
        """;

    private const string ForProblemSql = $"""
        {VisibleSubmissionsSql}
          and p.slug = @slug
          and s.created_at <= @timestamp
          and (not @mine or u.sub = @sub)
        """;

    private const string ForPlayerSql = $"""
        {VisibleSubmissionsSql}
          and lower(u.username) = lower(@username)
        """;

    private const string ProblemCountSql = $"select count(*)::int {ForProblemSql}";

    private const string ProblemPageSql = $"""
        select
            page.id,
            page.username,
            page.status,
            l.name as language,
            page.language_version,
            page.source_code,
            usage.runtime_ms,
            usage.memory_kb,
            page.created_at
        from (
            select s.id, u.username, s.status, setup.language_id, setup.language_version, s.source_code, s.created_at
            {ForProblemSql}
            order by
                case when @oldestFirst then s.created_at end,
                case when not @oldestFirst then s.created_at end desc,
                s.id
            limit @limit offset @offset
        ) page
        join languages l on l.id = page.language_id
        left join lateral (
            select max(r.runtime_ms) as runtime_ms, max(r.memory_kb) as memory_kb
            from submission_results r
            where r.submission_id = page.id
        ) usage on true
        order by
            case when @oldestFirst then page.created_at end,
            case when not @oldestFirst then page.created_at end desc,
            page.id
        """;

    private const string PlayerCountSql = $"""
        select count(*)::int {ForPlayerSql}
          and s.created_at <= @timestamp
        """;

    private const string PlayerPageSql = $"""
        select
            page.id,
            page.problem_slug,
            page.problem_title,
            page.status,
            l.name as language,
            page.language_version,
            page.created_at
        from (
            select
                s.id,
                p.slug as problem_slug,
                p.title as problem_title,
                s.status,
                setup.language_id,
                setup.language_version,
                s.created_at
            {ForPlayerSql}
              and s.created_at <= @timestamp
            order by s.created_at desc, s.id
            limit @limit offset @offset
        ) page
        join languages l on l.id = page.language_id
        order by page.created_at desc, page.id
        """;

    private const string PlayerDaysSql = $"""
        select to_char(s.created_at at time zone 'utc', 'YYYY-MM-DD') as date, count(*)::int as count
        {ForPlayerSql}
          and s.created_at >= @since
        group by 1
        order by 1
        """;

    public async Task<bool> HasSolvedAsync(string sub, string slug, CancellationToken cancellationToken)
    {
        var connection = await session.GetConnectionAsync(cancellationToken);

        return await connection.QuerySingleAsync<bool>(
            """
            select exists (
                select 1
                from submissions s
                join users u on u.id = s.user_id
                join problem_setups setup on setup.id = s.problem_setup_id
                join problem_versions pv on pv.id = setup.problem_version_id
                join problems p on p.id = pv.problem_id
                where u.sub = @sub
                  and p.slug = @slug
                  and s.kind = 'submit'
                  and s.status = 'accepted'
            )
            """,
            new { sub, slug },
            session.Transaction
        );
    }

    public async Task<PageResult<ProblemSubmission>> GetForProblemAsync(
        GetProblemSubmissionsQuery query,
        CancellationToken cancellationToken
    )
    {
        var connection = await session.GetConnectionAsync(cancellationToken);
        var criteria = new
        {
            published = (short)ProblemStatus.Published,
            sub = query.Sub,
            slug = query.Slug,
            timestamp = query.Page.Timestamp,
            mine = query.Mine,
            oldestFirst = query.OldestFirst,
            limit = query.Page.Size,
            offset = query.Page.Offset,
        };

        int total = await connection.QuerySingleAsync<int>(ProblemCountSql, criteria, session.Transaction);
        var rows = await connection.QueryAsync<ProblemSubmissionRow>(ProblemPageSql, criteria, session.Transaction);

        return new PageResult<ProblemSubmission>(
            [
                .. rows.Select(row => new ProblemSubmission(
                    row.Id,
                    row.Username,
                    StatusNames.ParseStatus(row.Status),
                    row.Language,
                    row.LanguageVersion,
                    row.SourceCode,
                    row.RuntimeMs,
                    row.MemoryKb,
                    row.CreatedAt
                )),
            ],
            total,
            query.Page.Page,
            query.Page.Size
        );
    }

    public async Task<PageResult<PlayerSubmission>> GetForPlayerAsync(
        GetPlayerSubmissionsQuery query,
        CancellationToken cancellationToken
    )
    {
        var connection = await session.GetConnectionAsync(cancellationToken);
        var criteria = new
        {
            published = (short)ProblemStatus.Published,
            sub = query.Sub,
            username = query.Username,
            timestamp = query.Page.Timestamp,
            limit = query.Page.Size,
            offset = query.Page.Offset,
        };

        int total = await connection.QuerySingleAsync<int>(PlayerCountSql, criteria, session.Transaction);
        var rows = await connection.QueryAsync<PlayerSubmissionRow>(PlayerPageSql, criteria, session.Transaction);

        return new PageResult<PlayerSubmission>(
            [
                .. rows.Select(row => new PlayerSubmission(
                    row.Id,
                    row.ProblemSlug,
                    row.ProblemTitle,
                    StatusNames.ParseStatus(row.Status),
                    row.Language,
                    row.LanguageVersion,
                    row.CreatedAt
                )),
            ],
            total,
            query.Page.Page,
            query.Page.Size
        );
    }

    public async Task<IReadOnlyList<SubmissionDay>> GetDaysAsync(
        GetPlayerSubmissionDaysQuery query,
        CancellationToken cancellationToken
    )
    {
        var connection = await session.GetConnectionAsync(cancellationToken);

        var rows = await connection.QueryAsync<SubmissionDayRow>(
            PlayerDaysSql,
            new
            {
                published = (short)ProblemStatus.Published,
                sub = query.Sub,
                username = query.Username,
                since = DateTime.UtcNow.Date.AddDays(1 - DaysShown),
            },
            session.Transaction
        );

        return
        [
            .. rows.Select(row => new SubmissionDay(
                DateOnly.ParseExact(row.Date, "yyyy-MM-dd", CultureInfo.InvariantCulture),
                row.Count
            )),
        ];
    }
}
