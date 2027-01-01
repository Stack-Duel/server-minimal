using System.Text.Json;
using Dapper;
using StackDuel.Server.Features.Submissions.Contracts;
using StackDuel.Server.Features.Submissions.Domain.Enums;
using StackDuel.Server.Platform.Persistence;

namespace StackDuel.Server.Features.Submissions.Persistence;

internal sealed record SubmissionDetailRow(
    Guid Id,
    Guid ProblemSetupId,
    string Kind,
    string Status,
    string? CompileOutput,
    int TestCount,
    DateTime CreatedAt,
    DateTime? CompletedAt
);

internal sealed record SubmissionResultRow(
    int Position,
    string Status,
    int? RuntimeMs,
    int? MemoryKb,
    bool IsSample,
    string Name,
    string? Input,
    string? ExpectedOutput,
    string? ActualOutput,
    string? Stdout,
    string? Stderr
);

internal sealed class SubmissionReadRepository(IDbSession session)
{
    public async Task<SubmissionDetail?> FindAsync(Guid id, string sub, CancellationToken cancellationToken)
    {
        var connection = await session.GetConnectionAsync(cancellationToken);

        var row = await connection.QuerySingleOrDefaultAsync<SubmissionDetailRow>(
            """
            select
                s.id,
                s.problem_setup_id,
                s.kind,
                s.status,
                s.compile_output,
                (
                    select count(*)::int
                    from problem_setup_test_suites link
                    join test_cases tc on tc.test_suite_id = link.test_suite_id
                    where link.problem_setup_id = s.problem_setup_id
                      and (tc.is_sample or s.kind = 'submit')
                ) as test_count,
                s.created_at,
                s.completed_at
            from submissions s
            join users u on u.id = s.user_id
            where s.id = @id
              and u.sub = @sub
            """,
            new { id, sub },
            session.Transaction
        );

        if (row is null)
            return null;

        var results = await GetResultsAsync(id, cancellationToken);

        return new SubmissionDetail(
            row.Id,
            row.ProblemSetupId,
            StatusNames.ParseKind(row.Kind),
            StatusNames.ParseStatus(row.Status),
            row.CompileOutput,
            results.Count(result => result.Status == TestStatus.Accepted),
            row.TestCount,
            results.Max(result => result.RuntimeMs),
            results.Max(result => result.MemoryKb),
            row.CreatedAt,
            row.CompletedAt,
            results
        );
    }

    private async Task<IReadOnlyList<SubmissionTestResult>> GetResultsAsync(
        Guid submissionId,
        CancellationToken cancellationToken
    )
    {
        var connection = await session.GetConnectionAsync(cancellationToken);

        var rows = await connection.QueryAsync<SubmissionResultRow>(
            """
            select
                r.position,
                r.status,
                r.runtime_ms,
                r.memory_kb,
                tc.is_sample,
                tc.name,
                case when tc.is_sample then tc.input::text end as input,
                case when tc.is_sample then tc.expected_output::text end as expected_output,
                case when tc.is_sample then r.actual_output end as actual_output,
                case when tc.is_sample then r.stdout end as stdout,
                case when tc.is_sample then r.stderr end as stderr
            from submission_results r
            join test_cases tc on tc.id = r.test_case_id
            where r.submission_id = @submissionId
            order by r.position
            """,
            new { submissionId },
            session.Transaction
        );

        return
        [
            .. rows.Select(row => new SubmissionTestResult(
                row.Position,
                StatusNames.ParseTestStatus(row.Status),
                row.RuntimeMs,
                row.MemoryKb,
                row.IsSample
                    ? new SubmissionTestOutput(
                        row.Name,
                        JsonElement.Parse(row.Input!),
                        JsonElement.Parse(row.ExpectedOutput!),
                        row.ActualOutput,
                        row.Stdout,
                        row.Stderr
                    )
                    : null
            )),
        ];
    }
}
