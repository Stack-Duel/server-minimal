namespace StackDuel.Server.Features.Execution.Domain;

internal enum JobStatus
{
    Pending,
    Completed,
    Failed,
}

internal sealed class SubmissionJob(
    Guid id,
    Guid submissionId,
    Guid claimId,
    string engine,
    short stepPosition,
    ExecutionState state,
    IReadOnlyList<ExecutionStep> steps,
    IEnumerable<StepAttempt> attempts
)
{
    private readonly List<StepAttempt> _attempts = [.. attempts];

    public Guid Id { get; } = id;

    public Guid SubmissionId { get; } = submissionId;

    public Guid ClaimId { get; } = claimId;

    public string Engine { get; } = engine;

    public short StepPosition { get; private set; } = stepPosition;

    public ExecutionState State { get; set; } = state;

    public JobStatus Status { get; private set; } = JobStatus.Pending;

    public string? FailureReason { get; private set; }

    public TimeSpan? Delay { get; private set; }

    public IReadOnlyList<StepAttempt> Attempts => _attempts;

    public ExecutionStep? CurrentStep => steps.FirstOrDefault(step => step.Position == StepPosition);

    public bool TryBegin(DateTime now)
    {
        if (CurrentStep is not { } step)
        {
            Fail($"The pipeline has no step {StepPosition}.");
            return false;
        }

        int latest = LatestIndex();

        if (latest >= 0 && _attempts[latest].Status == AttemptStatus.Waiting)
        {
            _attempts[latest] = _attempts[latest] with { Status = AttemptStatus.Running };
            return true;
        }

        if (latest >= 0 && _attempts[latest].Status == AttemptStatus.Running)
            _attempts[latest] = _attempts[latest] with { Status = AttemptStatus.Abandoned, CompletedAt = now };

        int used = _attempts.Count(attempt => attempt.StepPosition == StepPosition);

        if (used >= step.MaxAttempts)
        {
            Fail($"Step {step.Type} used all {step.MaxAttempts} attempts.");
            return false;
        }

        _attempts.Add(new StepAttempt(StepPosition, step.Type, used + 1, AttemptStatus.Running, 0, null, now, null));
        return true;
    }

    public void Apply(StepResult result, DateTime now)
    {
        ExecutionStep step = CurrentStep ?? throw new InvalidOperationException("The job has no current step.");
        int index = LatestIndex();

        if (index < 0 || _attempts[index].Status != AttemptStatus.Running)
            throw new InvalidOperationException("The job has no running attempt.");

        StepAttempt attempt = _attempts[index];

        if (result is StepResult.Waiting && now - attempt.StartedAt < step.MaxWait)
        {
            int checks = attempt.Checks + 1;
            _attempts[index] = attempt with { Status = AttemptStatus.Waiting, Checks = checks };
            Delay = step.DelayAfter(checks);
            return;
        }

        string? error = result switch
        {
            StepResult.Waiting => $"Nothing finished within {step.MaxWait.TotalSeconds:0} seconds.",
            StepResult.Retry retry => retry.Error,
            StepResult.RestartFrom restart => restart.Error,
            StepResult.Failed failed => failed.Error,
            _ => null,
        };

        _attempts[index] = attempt with
        {
            Status = error is null ? AttemptStatus.Succeeded : AttemptStatus.Failed,
            Error = error,
            CompletedAt = now,
        };

        switch (result)
        {
            case StepResult.Succeeded:
                Advance();
                break;
            case StepResult.Failed:
                Fail(error!);
                break;
            case StepResult.RestartFrom restart:
                StepPosition = steps.Single(candidate => candidate.Type == restart.Step).Position;
                State = ExecutionState.Empty;
                Delay = step.DelayAfter(attempt.Number);
                break;
            default:
                if (attempt.Number >= step.MaxAttempts)
                    Fail(error!);
                else
                    Delay = step.DelayAfter(attempt.Number);
                break;
        }
    }

    private void Advance()
    {
        ExecutionStep? next = steps
            .Where(step => step.Position > StepPosition)
            .OrderBy(step => step.Position)
            .FirstOrDefault();

        if (next is null)
        {
            Status = JobStatus.Completed;
            State = ExecutionState.Empty;
        }
        else
        {
            StepPosition = next.Position;
        }
    }

    private void Fail(string reason)
    {
        Status = JobStatus.Failed;
        FailureReason = reason;
        State = ExecutionState.Empty;
    }

    private int LatestIndex() => _attempts.FindLastIndex(attempt => attempt.StepPosition == StepPosition);
}
