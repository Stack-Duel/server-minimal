using Dapper;
using StackDuel.Server.Features.Problems.Domain.Enums;
using StackDuel.Server.Features.Problems.Domain.ValueObjects;
using StackDuel.Server.Features.Problems.Persistence;
using StackDuel.Server.Platform.Pagination;
using StackDuel.Server.Platform.Persistence;

namespace StackDuel.Server.Features.Studio.Persistence;

internal sealed record StudioAuthor(Guid Id, bool CanManage);

internal sealed record ProblemContent(Title Title, Question Question, Difficulty Difficulty, IReadOnlyList<Tag> Tags);

internal sealed record StudioProblemRow(
    Guid Id,
    string Slug,
    string Title,
    string Question,
    short Status,
    int Difficulty,
    bool HasUnpublishedChanges,
    int? PublishedVersion,
    string? Author,
    string[] Tags,
    string[] Languages,
    DateTime CreatedAt,
    DateTime? UpdatedAt
);

internal sealed class StudioProblemRepository(IDbSession session)
{
    private const string Columns = """
        select
            p.id,
            p.slug,
            p.title,
            p.question,
            p.status,
            p.difficulty,
            v.id is not null
                and (v.question, v.difficulty) is distinct from (p.question, p.difficulty) as has_unpublished_changes,
            v.version_number as published_version,
            u.username as author,
            array(
                select t.name::text
                from problem_tags pt
                join tags t on t.id = pt.tag_id
                where pt.problem_id = p.id
                order by t.name
            ) as tags,
            array(
                select distinct l.name::text
                from problem_setups s
                join languages l on l.id = s.language_id
                where s.problem_version_id = v.id
                  and s.superseded_at is null
                order by 1
            ) as languages,
            p.created_at,
            p.updated_at
        """;

    private const string Visible = """
        from problems p
        left join problem_versions v on v.problem_id = p.id and v.superseded_at is null
        left join users u on u.id = p.created_by
        where p.deleted_at is null
          and (@canManage or p.created_by = @userId)
        """;

    private const string Filter = """
          and p.created_at <= @timestamp
          and (@status is null or p.status = @status)
          and (@term is null or p.title ilike @term escape '\' or p.slug ilike @term escape '\')
        """;

    public async Task<(IReadOnlyList<StudioProblemRow> Rows, int Total)> GetPageAsync(
        StudioAuthor author,
        PageRequest page,
        string? search,
        ProblemStatus? status,
        CancellationToken cancellationToken
    )
    {
        var connection = await session.GetConnectionAsync(cancellationToken);
        var criteria = new
        {
            userId = author.Id,
            canManage = author.CanManage,
            timestamp = page.Timestamp,
            status = (short?)status,
            term = string.IsNullOrWhiteSpace(search)
                ? null
                : $"%{ProblemReadRepository.EscapeLikePattern(search.Trim())}%",
            limit = page.Size,
            offset = page.Offset,
        };

        int total = await connection.QuerySingleAsync<int>(
            $"""
            select count(*)::int
            {Visible}
            {Filter}
            """,
            criteria,
            session.Transaction
        );
        var rows = await connection.QueryAsync<StudioProblemRow>(
            $"""
            {Columns}
            {Visible}
            {Filter}
            order by p.created_at desc, p.id
            limit @limit offset @offset
            """,
            criteria,
            session.Transaction
        );

        return ([.. rows], total);
    }

    public async Task<StudioProblemRow?> FindAsync(
        StudioAuthor author,
        Guid problemId,
        CancellationToken cancellationToken
    )
    {
        var connection = await session.GetConnectionAsync(cancellationToken);

        return await connection.QuerySingleOrDefaultAsync<StudioProblemRow>(
            $"""
            {Columns}
            {Visible}
              and p.id = @problemId
            """,
            new
            {
                userId = author.Id,
                canManage = author.CanManage,
                problemId,
            },
            session.Transaction
        );
    }

    public async Task<bool> TryAddAsync(
        Guid id,
        Slug slug,
        ProblemContent content,
        Guid authorId,
        CancellationToken cancellationToken
    )
    {
        var connection = await session.GetConnectionAsync(cancellationToken);

        int added = await connection.ExecuteAsync(
            """
            insert into problems (id, slug, title, status, question, difficulty, created_by)
            values (@id, @slug, @title, @status, @question, @difficulty, @authorId)
            on conflict (lower(slug)) do nothing
            """,
            new
            {
                id,
                slug = slug.Value,
                title = content.Title.Value,
                status = (short)ProblemStatus.Draft,
                question = content.Question.Value,
                difficulty = content.Difficulty.Value,
                authorId,
            },
            session.Transaction
        );

        return added == 1;
    }

    public async Task<bool> TryUpdateAsync(
        Guid id,
        ProblemContent content,
        Guid editorId,
        CancellationToken cancellationToken
    )
    {
        var connection = await session.GetConnectionAsync(cancellationToken);

        int updated = await connection.ExecuteAsync(
            """
            update problems p
            set title = @title,
                question = @question,
                difficulty = @difficulty,
                has_unpublished_changes = exists (
                    select 1
                    from problem_versions v
                    where v.problem_id = p.id
                      and v.superseded_at is null
                      and (v.question, v.difficulty) is distinct from (@question, @difficulty)
                ),
                updated_at = now(),
                updated_by = @editorId
            where p.id = @id
              and p.deleted_at is null
              and p.status <> all(@locked)
            """,
            new
            {
                id,
                title = content.Title.Value,
                question = content.Question.Value,
                difficulty = content.Difficulty.Value,
                editorId,
                locked = new[] { (short)ProblemStatus.Pending, (short)ProblemStatus.Archived },
            },
            session.Transaction
        );

        return updated == 1;
    }

    public async Task<bool> TryArchiveAsync(Guid id, Guid editorId, CancellationToken cancellationToken)
    {
        var connection = await session.GetConnectionAsync(cancellationToken);

        int updated = await connection.ExecuteAsync(
            """
            update problems
            set status = @archived, updated_at = now(), updated_by = @editorId
            where id = @id
              and deleted_at is null
              and status <> all(@refused)
            """,
            new
            {
                id,
                editorId,
                archived = (short)ProblemStatus.Archived,
                refused = new[] { (short)ProblemStatus.Pending, (short)ProblemStatus.Archived },
            },
            session.Transaction
        );

        return updated == 1;
    }

    public async Task<bool> TryRestoreAsync(Guid id, Guid editorId, CancellationToken cancellationToken)
    {
        var connection = await session.GetConnectionAsync(cancellationToken);

        int updated = await connection.ExecuteAsync(
            """
            update problems p
            set status = case
                    when exists (select 1 from problem_versions v where v.problem_id = p.id and v.superseded_at is null)
                        then @published
                    else @draft
                end,
                updated_at = now(),
                updated_by = @editorId
            where p.id = @id
              and p.deleted_at is null
              and p.status = @archived
            """,
            new
            {
                id,
                editorId,
                archived = (short)ProblemStatus.Archived,
                published = (short)ProblemStatus.Published,
                draft = (short)ProblemStatus.Draft,
            },
            session.Transaction
        );

        return updated == 1;
    }

    public async Task ReplaceTagsAsync(
        Guid problemId,
        IReadOnlyList<Tag> tags,
        Guid editorId,
        CancellationToken cancellationToken
    )
    {
        var connection = await session.GetConnectionAsync(cancellationToken);
        string[] names = [.. tags.Select(tag => tag.Value).Order(StringComparer.Ordinal)];
        Guid[] ids = [.. names.Select(_ => Guid.CreateVersion7())];

        await connection.ExecuteAsync(
            """
            insert into tags (id, name, created_by)
            select wanted.id, wanted.name, @editorId
            from unnest(@ids, @names) as wanted (id, name)
            on conflict (name) do nothing;

            delete from problem_tags pt
            using tags t
            where t.id = pt.tag_id
              and pt.problem_id = @problemId
              and t.name <> all(@names);

            insert into problem_tags (problem_id, tag_id, created_by)
            select @problemId, t.id, @editorId
            from tags t
            where t.name = any(@names)
            on conflict do nothing;
            """,
            new
            {
                problemId,
                editorId,
                ids,
                names,
            },
            session.Transaction
        );
    }
}
