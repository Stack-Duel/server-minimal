namespace StackDuel.Server.Features.Execution.Domain;

internal enum AttemptStatus
{
    Running,
    Waiting,
    Succeeded,
    Failed,
    Abandoned,
}

internal sealed record StepAttempt(
    short StepPosition,
    StepType StepType,
    int Number,
    AttemptStatus Status,
    int Checks,
    string? Error,
    DateTime StartedAt,
    DateTime? CompletedAt
);
