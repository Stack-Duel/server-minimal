using StackDuel.Kernel.Domain;
using StackDuel.Kernel.Messaging;
using StackDuel.Server.Features.Execution.Domain;
using StackDuel.Server.Features.Execution.Engines;
using StackDuel.Server.Features.Execution.Persistence;
using StackDuel.Server.Features.Execution.Programs;
using StackDuel.Server.Features.Execution.Steps;
using StackDuel.Server.Features.Submissions.Domain.Entities;
using StackDuel.Server.Features.Submissions.Domain.Enums;
using StackDuel.Server.Features.Submissions.Persistence;
using StackDuel.Server.Features.Submissions.Realtime;

namespace StackDuel.Server.Features.Execution.Processing;

internal sealed partial class ExecutionProcessor(
    SubmissionJobRepository jobs,
    SubmissionRepository submissions,
    ExecutionEngineRegistry engines,
    IEnumerable<IStepHandler> handlers,
    IUnitOfWork unitOfWork,
    IDomainEventDispatcher domainEvents,
    SubmissionNotifier notifier,
    ILogger<ExecutionProcessor> logger
)
{
    private static readonly TimeSpan MinWait = TimeSpan.FromMilliseconds(250);

    public async Task<ProcessOutcome> ProcessAsync(Guid submissionId, CancellationToken cancellationToken)
    {
        while (await jobs.ClaimAsync(submissionId, cancellationToken) is { } job)
        {
            await RunStepAsync(job, cancellationToken);

            if (job is { Status: JobStatus.Pending, Delay: { } delay })
                return new ProcessOutcome.ContinueIn(delay);
        }

        return await jobs.FindWaitAsync(submissionId, cancellationToken) switch
        {
            null => new ProcessOutcome.Missing(),
            { IsPending: false } => new ProcessOutcome.Finished(),
            { WaitSeconds: var seconds } => new ProcessOutcome.ContinueIn(
                TimeSpan.FromSeconds(Math.Max(seconds, MinWait.TotalSeconds))
            ),
        };
    }

    private async Task RunStepAsync(SubmissionJob job, CancellationToken cancellationToken)
    {
        Submission submission = await submissions.GetAsync(job.SubmissionId, cancellationToken);

        if (!job.TryBegin(DateTime.UtcNow))
        {
            await SaveAsync(job, submission, cancellationToken);
            return;
        }

        bool isFirstStep = submission.Status == SubmissionStatus.Queued;
        submission.Start();

        if (!await BeginAsync(job, submission, cancellationToken))
            return;

        if (isFirstStep)
            await notifier.NotifyAsync(submission);

        ExecutionStep step = job.CurrentStep!;
        StepResult result = await RunAsync(job, submission, step, cancellationToken);

        job.Apply(result, DateTime.UtcNow);
        LogStep(logger, step.Type, job.SubmissionId, result.GetType().Name);
        await SaveAsync(job, submission, CancellationToken.None);
    }

    private async Task<bool> BeginAsync(SubmissionJob job, Submission submission, CancellationToken cancellationToken)
    {
        await using ITransactionScope transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);

        if (!await jobs.SaveAttemptsAsync(job, cancellationToken))
            return false;

        await submissions.UpdateAsync(submission, cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return true;
    }

    private async Task<StepResult> RunAsync(
        SubmissionJob job,
        Submission submission,
        ExecutionStep step,
        CancellationToken cancellationToken
    )
    {
        if (engines.Find(job.Engine) is not { } engine)
            return new StepResult.Retry($"The {job.Engine} engine is not configured.");

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(step.Timeout);

        try
        {
            return await handlers
                .Single(handler => handler.Type == step.Type)
                .ExecuteAsync(new StepContext(job, submission, engine), timeout.Token);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return new StepResult.Retry("The server stopped while the step was running.");
        }
        catch (OperationCanceledException)
        {
            return new StepResult.Retry($"The step took longer than {step.Timeout.TotalSeconds:0} seconds.");
        }
        catch (EngineException exception)
        {
            return exception.IsTransient
                ? new StepResult.Retry(exception.Message)
                : new StepResult.Failed(exception.Message);
        }
        catch (UnsupportedProgramException exception)
        {
            return new StepResult.Failed(exception.Message);
        }
        catch (Exception exception)
        {
            LogUnexpected(logger, exception, step.Type, job.SubmissionId);
            return new StepResult.Retry(exception.Message);
        }
    }

    private async Task SaveAsync(SubmissionJob job, Submission submission, CancellationToken cancellationToken)
    {
        if (job.Status == JobStatus.Failed)
        {
            LogFailed(logger, job.SubmissionId, job.FailureReason);

            if (!submission.IsFinished)
                submission.Fail();
        }

        await using ITransactionScope transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);

        if (!await jobs.SaveAttemptsAsync(job, cancellationToken))
        {
            LogLostClaim(logger, job.SubmissionId);
            return;
        }

        await jobs.ReleaseAsync(job, cancellationToken);
        await submissions.UpdateAsync(submission, cancellationToken);
        await domainEvents.DispatchAsync(submission.PopDomainEvents(), cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        if (submission.IsFinished)
            await notifier.NotifyAsync(submission);
    }

    [LoggerMessage(Level = LogLevel.Debug, Message = "Step {Step} of submission {SubmissionId} ended as {Result}.")]
    private static partial void LogStep(ILogger logger, StepType step, Guid submissionId, string result);

    [LoggerMessage(Level = LogLevel.Error, Message = "Submission {SubmissionId} could not be run: {Reason}")]
    private static partial void LogFailed(ILogger logger, Guid submissionId, string? reason);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Another worker took over submission {SubmissionId}.")]
    private static partial void LogLostClaim(ILogger logger, Guid submissionId);

    [LoggerMessage(Level = LogLevel.Error, Message = "Step {Step} of submission {SubmissionId} threw.")]
    private static partial void LogUnexpected(ILogger logger, Exception exception, StepType step, Guid submissionId);
}
