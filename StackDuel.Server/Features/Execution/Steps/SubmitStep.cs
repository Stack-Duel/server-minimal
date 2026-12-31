using System.Text.Json;
using StackDuel.Server.Features.Execution.Domain;
using StackDuel.Server.Features.Execution.Engines;
using StackDuel.Server.Features.Execution.Persistence;
using StackDuel.Server.Features.Execution.Programs;
using StackDuel.Server.Features.Problems.Domain.Enums;

namespace StackDuel.Server.Features.Execution.Steps;

internal sealed class SubmitStep(ExecutionSetupRepository setups) : IStepHandler
{
    public StepType Type => StepType.Submit;

    public async Task<StepResult> ExecuteAsync(StepContext context, CancellationToken cancellationToken)
    {
        (SubmissionJob job, var submission, IExecutionEngine engine) = context;

        ExecutionSetup? setup = await setups.FindAsync(submission.ProblemSetupId, engine.Name, cancellationToken);

        if (setup is null)
            return new StepResult.Failed($"{engine.Name} has no runtime for this problem setup.");

        var tests = await setups.GetTestCasesAsync(submission.ProblemSetupId, submission.Kind, cancellationToken);

        if (tests.Count == 0)
            return new StepResult.Failed("The problem setup has no test cases to run.");

        bool isStdio = setup.Program.TestType == TestType.Stdio;
        string? marker = isStdio ? null : $"result-{Guid.NewGuid():N}:";
        string program = ProgramWriter.Write(setup.Program, submission.SourceCode, marker ?? "");

        var tokens = await engine.SubmitAsync(
            [
                .. tests.Select(test => new EngineRun(
                    setup.EngineRuntime,
                    program,
                    isStdio ? JsonElement.Parse(test.Input).GetString()! : test.Input,
                    setup.CpuTimeLimitMs,
                    setup.MemoryLimitKb
                )),
            ],
            cancellationToken
        );

        job.State = new ExecutionState(marker, [.. tests.Zip(tokens, (test, token) => new TestRun(test.Id, token))]);

        return new StepResult.Succeeded();
    }
}
