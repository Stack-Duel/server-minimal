using Dapper;
using StackDuel.Server.Features.Submissions.Domain.Entities;
using StackDuel.Server.Features.Submissions.Domain.Enums;
using StackDuel.Server.Platform.Persistence;

namespace StackDuel.Server.Features.Submissions.Persistence;

internal sealed record SubmissionRow(
    Guid Id,
    Guid UserId,
    Guid ProblemSetupId,
    string Kind,
    string SourceCode,
    string Status,
    DateTime CreatedAt
);

internal sealed record SubmitterRow(Guid Id, bool CanSubmit, int Unfinished);

internal sealed class SubmissionRepository(IDbSession session)
{
    public async Task<SubmitterRow?> FindSubmitterAsync(string sub, CancellationToken cancellationToken)
    {
        var connection = await session.GetConnectionAsync(cancellationToken);

        return await connection.QuerySingleOrDefaultAsync<SubmitterRow>(
            """
            select
                u.id,
                exists (
                    select 1
                    from groups g
                    join group_roles gr on gr.group_id = g.id
                    join role_permissions rp on rp.role_id = gr.role_id
                    join permissions p on p.id = rp.permission_id
                    where p.code = 'submission:create'
                      and (
                          g.name = 'default-user'
                          or exists (select 1 from user_groups ug where ug.user_id = u.id and ug.group_id = g.id)
                      )
                ) as can_submit,
                (
                    select count(*)::int
                    from submissions s
                    where s.user_id = u.id and s.completed_at is null
                ) as unfinished
            from users u
            where u.sub = @sub
            """,
            new { sub },
            session.Transaction
        );
    }

    public async Task<Submission> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        var connection = await session.GetConnectionAsync(cancellationToken);

        var row = await connection.QuerySingleAsync<SubmissionRow>(
            """
            select id, user_id, problem_setup_id, kind, source_code, status, created_at
            from submissions
            where id = @id
            """,
            new { id },
            session.Transaction
        );

        return Submission.Rehydrate(
            row.Id,
            row.UserId,
            row.ProblemSetupId,
            StatusNames.ParseKind(row.Kind),
            row.SourceCode,
            StatusNames.ParseStatus(row.Status),
            row.CreatedAt
        );
    }

    public async Task AddAsync(Submission submission, CancellationToken cancellationToken)
    {
        var connection = await session.GetConnectionAsync(cancellationToken);

        await connection.ExecuteAsync(
            """
            insert into submissions (id, user_id, problem_setup_id, kind, source_code, status, created_at)
            values (@Id, @UserId, @ProblemSetupId, @kind, @SourceCode, @status, @CreatedAt)
            """,
            new
            {
                submission.Id,
                submission.UserId,
                submission.ProblemSetupId,
                kind = submission.Kind.ToName(),
                submission.SourceCode,
                status = submission.Status.ToName(),
                submission.CreatedAt,
            },
            session.Transaction
        );
    }

    public async Task UpdateAsync(Submission submission, CancellationToken cancellationToken)
    {
        var connection = await session.GetConnectionAsync(cancellationToken);

        await connection.ExecuteAsync(
            """
            update submissions
            set status = @status,
                compile_output = @CompileOutput,
                completed_at = @CompletedAt
            where id = @Id
              and completed_at is null
            """,
            new
            {
                submission.Id,
                status = submission.Status.ToName(),
                submission.CompileOutput,
                submission.CompletedAt,
            },
            session.Transaction
        );

        foreach ((int index, SubmissionResult result) in submission.Results.Index())
            await connection.ExecuteAsync(
                """
                insert into submission_results (
                    submission_id, position, test_case_id, status, actual_output, stdout, stderr, runtime_ms, memory_kb
                )
                values (
                    @submissionId, @position, @TestCaseId, @status, @ActualOutput, @Stdout, @Stderr, @RuntimeMs, @MemoryKb
                )
                """,
                new
                {
                    submissionId = submission.Id,
                    position = index + 1,
                    result.TestCaseId,
                    status = result.Status.ToName(),
                    result.ActualOutput,
                    result.Stdout,
                    result.Stderr,
                    result.RuntimeMs,
                    result.MemoryKb,
                },
                session.Transaction
            );
    }
}
