namespace StackDuel.Server.Features.Execution.Domain;

internal abstract record StepResult
{
    public sealed record Succeeded : StepResult;

    public sealed record Waiting : StepResult;

    public sealed record Retry(string Error) : StepResult;

    public sealed record RestartFrom(StepType Step, string Error) : StepResult;

    public sealed record Failed(string Error) : StepResult;
}
