using StackDuel.Server.Features.Execution.Domain;
using StackDuel.Server.Features.Execution.Engines;
using StackDuel.Server.Features.Submissions.Domain.Entities;

namespace StackDuel.Server.Features.Execution.Steps;

internal sealed record StepContext(SubmissionJob Job, Submission Submission, IExecutionEngine Engine);

internal interface IStepHandler
{
    StepType Type { get; }

    Task<StepResult> ExecuteAsync(StepContext context, CancellationToken cancellationToken);
}
