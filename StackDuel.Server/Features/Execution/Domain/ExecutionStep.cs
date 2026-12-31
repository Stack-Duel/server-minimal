namespace StackDuel.Server.Features.Execution.Domain;

internal enum StepType
{
    Submit,
    Collect,
    Evaluate,
}

internal sealed record ExecutionStep(
    short Position,
    StepType Type,
    int MaxAttempts,
    TimeSpan Timeout,
    TimeSpan MaxWait,
    TimeSpan Delay,
    TimeSpan MaxDelay
)
{
    private const double Backoff = 1.7;

    public TimeSpan DelayAfter(int tries) =>
        TimeSpan.FromMilliseconds(
            Math.Min(Delay.TotalMilliseconds * Math.Pow(Backoff, Math.Max(0, tries - 1)), MaxDelay.TotalMilliseconds)
        );
}
