using StackDuel.Server.Features.Execution.Domain;
using StackDuel.Server.Features.Execution.Engines;
using StackDuel.Server.Features.Execution.Persistence;
using StackDuel.Server.Features.Execution.Programs;
using StackDuel.Server.Features.Problems.Domain.Enums;
using StackDuel.Server.Features.Submissions.Domain.Entities;
using StackDuel.Server.Features.Submissions.Domain.Enums;

namespace StackDuel.Server.Features.Execution.Steps;

internal sealed class EvaluateStep(ExecutionSetupRepository setups) : IStepHandler
{
    private const string NoResult = "The program ended before returning a result.";

    public StepType Type => StepType.Evaluate;

    public async Task<StepResult> ExecuteAsync(StepContext context, CancellationToken cancellationToken)
    {
        Submission submission = context.Submission;
        var tests = await setups.GetTestCasesAsync(submission.ProblemSetupId, submission.Kind, cancellationToken);
        var runs = context.Job.State.Runs.ToDictionary(run => run.TestCaseId);

        if (tests.Count == 0 || tests.Any(test => runs.GetValueOrDefault(test.Id)?.Output is null))
            return new StepResult.Failed("Some test cases have no output to check.");

        TestType testType = context.Job.State.Marker is null ? TestType.Stdio : TestType.Function;

        submission.Complete(
            [.. tests.Select(test => Evaluate(test, runs[test.Id].Output!, testType))],
            tests.Select(test => runs[test.Id].Output!.CompileOutput).FirstOrDefault(output => output is not null)
        );

        return new StepResult.Succeeded();
    }

    private static SubmissionResult Evaluate(ExecutionTestCase test, RunOutput output, TestType testType)
    {
        bool endedEarly = output is { Status: EngineRunStatus.Finished, Result: null } && testType != TestType.Stdio;

        TestStatus status = output.Status switch
        {
            EngineRunStatus.CompileError => TestStatus.CompileError,
            EngineRunStatus.TimeLimitExceeded => TestStatus.TimeLimitExceeded,
            EngineRunStatus.Finished when endedEarly => TestStatus.RuntimeError,
            EngineRunStatus.Finished => OutputComparer.Matches(testType, test.ExpectedOutput, output.Result ?? "")
                ? TestStatus.Accepted
                : TestStatus.WrongAnswer,
            _ => TestStatus.RuntimeError,
        };

        return new SubmissionResult(
            test.Id,
            status,
            output.Result,
            output.Stdout,
            endedEarly ? output.Stderr ?? NoResult : output.Stderr,
            output.RuntimeMs,
            output.MemoryKb
        );
    }
}
