using System.Text.Json;
using Dapper;
using StackDuel.Server.Features.Execution.Domain;
using StackDuel.Server.Platform.Persistence;

namespace StackDuel.Server.Features.Execution.Persistence;

internal sealed record ClaimedJobRow(
    Guid Id,
    Guid SubmissionId,
    Guid PipelineId,
    string Engine,
    short StepPosition,
    string State
);

internal sealed record JobWaitRow(bool IsPending, double WaitSeconds);

internal sealed record ExecutionStepRow(
    short Position,
    string StepType,
    short MaxAttempts,
    short TimeoutSeconds,
    short MaxWaitSeconds,
    int DelayMs,
    int MaxDelayMs
);

internal sealed record StepAttemptRow(
    short StepPosition,
    string StepType,
    short AttemptNumber,
    string Status,
    int Checks,
    string? Error,
    DateTime StartedAt,
    DateTime? CompletedAt
);

internal sealed class SubmissionJobRepository(IDbSession session)
{
    private const int LeaseMarginSeconds = 30;

    public async Task<Guid?> FindPipelineAsync(Guid setupId, string[] engines, CancellationToken cancellationToken)
    {
        var connection = await session.GetConnectionAsync(cancellationToken);

        return await connection.QueryFirstOrDefaultAsync<Guid?>(
            """
            select p.id
            from problem_setups s
            join languages l on l.id = s.language_id and l.is_active
            join language_versions lv
                on lv.language_id = s.language_id and lv.version = s.language_version and lv.is_active
            join execution_runtimes r
                on r.language_id = s.language_id and r.language_version = s.language_version
            join execution_pipelines p on p.engine = r.engine and p.is_active
            where s.id = @setupId
              and p.engine = any(@engines)
            order by p.priority, p.id
            limit 1
            """,
            new { setupId, engines },
            session.Transaction
        );
    }

    public async Task AddAsync(Guid submissionId, Guid pipelineId, CancellationToken cancellationToken)
    {
        var connection = await session.GetConnectionAsync(cancellationToken);

        await connection.ExecuteAsync(
            """
            insert into submission_jobs (id, submission_id, pipeline_id, step_position, status)
            select @id, @submissionId, @pipelineId, min(position), 'pending'
            from execution_pipeline_steps
            where pipeline_id = @pipelineId
            """,
            new
            {
                id = Guid.CreateVersion7(),
                submissionId,
                pipelineId,
            },
            session.Transaction
        );
    }

    public async Task<SubmissionJob?> ClaimAsync(Guid submissionId, CancellationToken cancellationToken)
    {
        var connection = await session.GetConnectionAsync(cancellationToken);
        Guid claimId = Guid.NewGuid();

        var row = await connection.QuerySingleOrDefaultAsync<ClaimedJobRow>(
            """
            update submission_jobs job
            set claim_id = @claimId,
                available_at = now() + make_interval(secs => next.lease_seconds)
            from (
                select
                    due.id,
                    p.engine,
                    coalesce(
                        (
                            select step.timeout_seconds
                            from execution_pipeline_steps step
                            where step.pipeline_id = due.pipeline_id and step.position = due.step_position
                        ),
                        0
                    ) + @LeaseMarginSeconds as lease_seconds
                from submission_jobs due
                join execution_pipelines p on p.id = due.pipeline_id
                where due.submission_id = @submissionId
                  and due.status = 'pending'
                  and due.available_at <= now()
                for update of due skip locked
            ) next
            where job.id = next.id
            returning job.id, job.submission_id, job.pipeline_id, next.engine, job.step_position, job.state::text as state
            """,
            new
            {
                submissionId,
                claimId,
                LeaseMarginSeconds,
            },
            session.Transaction
        );

        if (row is null)
            return null;

        var steps = await connection.QueryAsync<ExecutionStepRow>(
            """
            select position, step_type, max_attempts, timeout_seconds, max_wait_seconds, delay_ms, max_delay_ms
            from execution_pipeline_steps
            where pipeline_id = @PipelineId
            order by position
            """,
            new { row.PipelineId },
            session.Transaction
        );

        var attempts = await connection.QueryAsync<StepAttemptRow>(
            """
            select step_position, step_type, attempt_number, status, checks, error, started_at, completed_at
            from submission_job_attempts
            where job_id = @Id
            order by step_position, attempt_number
            """,
            new { row.Id },
            session.Transaction
        );

        return new SubmissionJob(
            row.Id,
            row.SubmissionId,
            claimId,
            row.Engine,
            row.StepPosition,
            row.State == "{}"
                ? ExecutionState.Empty
                : JsonSerializer.Deserialize(row.State, ExecutionStateJsonContext.Default.ExecutionState)!,
            [.. steps.Select(ToStep)],
            attempts.Select(ToAttempt)
        );
    }

    public async Task<JobWaitRow?> FindWaitAsync(Guid submissionId, CancellationToken cancellationToken)
    {
        var connection = await session.GetConnectionAsync(cancellationToken);

        return await connection.QuerySingleOrDefaultAsync<JobWaitRow>(
            """
            select
                status = 'pending' as is_pending,
                greatest(extract(epoch from available_at - now()), 0)::double precision as wait_seconds
            from submission_jobs
            where submission_id = @submissionId
            """,
            new { submissionId },
            session.Transaction
        );
    }

    public async Task<bool> SaveAttemptsAsync(SubmissionJob job, CancellationToken cancellationToken)
    {
        var connection = await session.GetConnectionAsync(cancellationToken);

        bool owned = await connection.ExecuteScalarAsync<bool>(
            """
            select exists (
                select 1
                from submission_jobs
                where id = @Id and claim_id = @ClaimId
                for update
            )
            """,
            new { job.Id, job.ClaimId },
            session.Transaction
        );

        if (!owned)
            return false;

        foreach (StepAttempt attempt in job.Attempts)
            await connection.ExecuteAsync(
                """
                insert into submission_job_attempts (
                    job_id, step_position, attempt_number, step_type, status, checks, error, started_at, completed_at
                )
                values (
                    @jobId, @StepPosition, @number, @stepType, @status, @Checks, @error, @StartedAt, @CompletedAt
                )
                on conflict (job_id, step_position, attempt_number) do update
                set status = excluded.status,
                    checks = excluded.checks,
                    error = excluded.error,
                    completed_at = excluded.completed_at
                where submission_job_attempts.completed_at is null
                """,
                new
                {
                    jobId = job.Id,
                    attempt.StepPosition,
                    number = (short)attempt.Number,
                    stepType = attempt.StepType.ToString().ToLowerInvariant(),
                    status = attempt.Status.ToString().ToLowerInvariant(),
                    attempt.Checks,
                    error = Clean(attempt.Error),
                    attempt.StartedAt,
                    attempt.CompletedAt,
                },
                session.Transaction
            );

        return true;
    }

    public async Task ReleaseAsync(SubmissionJob job, CancellationToken cancellationToken)
    {
        var connection = await session.GetConnectionAsync(cancellationToken);

        string state = JsonSerializer.Serialize(job.State, ExecutionStateJsonContext.Default.ExecutionState);

        await connection.ExecuteAsync(
            """
            update submission_jobs
            set step_position = @StepPosition,
                status = @status,
                state = @state::jsonb,
                failure_reason = @reason,
                available_at = now() + make_interval(secs => @delaySeconds),
                claim_id = null,
                completed_at = @completedAt
            where id = @Id and claim_id = @ClaimId
            """,
            new
            {
                job.Id,
                job.ClaimId,
                job.StepPosition,
                status = job.Status.ToString().ToLowerInvariant(),
                state,
                reason = Clean(job.FailureReason),
                delaySeconds = job.Delay?.TotalSeconds ?? 0,
                completedAt = job.Status == JobStatus.Pending ? (DateTime?)null : DateTime.UtcNow,
            },
            session.Transaction
        );
    }

    private static string? Clean(string? text) => text?.Replace("\0", "", StringComparison.Ordinal);

    private static ExecutionStep ToStep(ExecutionStepRow row) =>
        new(
            row.Position,
            Enum.Parse<StepType>(row.StepType, ignoreCase: true),
            row.MaxAttempts,
            TimeSpan.FromSeconds(row.TimeoutSeconds),
            TimeSpan.FromSeconds(row.MaxWaitSeconds),
            TimeSpan.FromMilliseconds(row.DelayMs),
            TimeSpan.FromMilliseconds(row.MaxDelayMs)
        );

    private static StepAttempt ToAttempt(StepAttemptRow row) =>
        new(
            row.StepPosition,
            Enum.Parse<StepType>(row.StepType, ignoreCase: true),
            row.AttemptNumber,
            Enum.Parse<AttemptStatus>(row.Status, ignoreCase: true),
            row.Checks,
            row.Error,
            row.StartedAt,
            row.CompletedAt
        );
}
