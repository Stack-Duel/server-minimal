namespace StackDuel.Server.Features.Execution.Processing;

internal abstract record ProcessOutcome
{
    private ProcessOutcome() { }

    public sealed record Finished : ProcessOutcome;

    public sealed record Missing : ProcessOutcome;

    public sealed record ContinueIn(TimeSpan Delay) : ProcessOutcome;
}
