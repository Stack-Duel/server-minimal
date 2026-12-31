using StackDuel.Server.Features.Execution.Domain;
using StackDuel.Server.Features.Execution.Engines;
using StackDuel.Server.Features.Execution.Programs;

namespace StackDuel.Server.Features.Execution.Steps;

internal sealed class CollectStep : IStepHandler
{
    public StepType Type => StepType.Collect;

    public async Task<StepResult> ExecuteAsync(StepContext context, CancellationToken cancellationToken)
    {
        ExecutionState state = context.Job.State;
        string[] pending = [.. state.Runs.Where(run => run.Output is null).Select(run => run.Token)];

        if (pending.Length > 0)
        {
            var results = await context.Engine.GetResultsAsync(pending, cancellationToken);
            EngineRunResult? broken = results.FirstOrDefault(result => result.Status == EngineRunStatus.EngineError);

            if (broken is not null)
                return new StepResult.RestartFrom(
                    StepType.Submit,
                    $"{context.Engine.Name} could not finish a run: {ProgramOutput.Log(broken.Stderr) ?? "no details"}"
                );

            var finished = results
                .Where(result => result.Status != EngineRunStatus.Pending)
                .ToDictionary(result => result.Token, result => ToOutput(result, state.Marker));

            state = state with
            {
                Runs =
                [
                    .. state.Runs.Select(run =>
                        run with
                        {
                            Output = run.Output ?? finished.GetValueOrDefault(run.Token),
                        }
                    ),
                ],
            };
            context.Job.State = state;
        }

        return state.Runs.All(run => run.Output is not null) ? new StepResult.Succeeded() : new StepResult.Waiting();
    }

    private static RunOutput ToOutput(EngineRunResult run, string? marker)
    {
        (string? result, string? logs) = ProgramOutput.Split(run.Stdout, marker);

        return new RunOutput(
            run.Status,
            result,
            logs,
            ProgramOutput.Log(run.Stderr),
            ProgramOutput.Log(run.CompileOutput),
            run.RuntimeMs,
            run.MemoryKb
        );
    }
}
