using System.Text;
using Ardalis.Result;
using FluentValidation;
using StackDuel.Kernel.Domain;
using StackDuel.Kernel.Messaging;
using StackDuel.Server.Features.Execution.Engines;
using StackDuel.Server.Features.Execution.Persistence;
using StackDuel.Server.Features.Problems.Persistence;
using StackDuel.Server.Features.Submissions.Contracts;
using StackDuel.Server.Features.Submissions.Domain.Entities;
using StackDuel.Server.Features.Submissions.Messages;
using StackDuel.Server.Features.Submissions.Persistence;
using StackDuel.Server.Platform.Messaging;

namespace StackDuel.Server.Features.Submissions.Operations.CreateSubmission;

public sealed record CreateSubmissionCommand(string Sub, string Slug, Guid SetupId, CreateSubmissionRequest Submission)
    : ICommand<Result<SubmissionDetail>>;

internal sealed partial class CreateSubmissionHandler(
    SubmissionRepository submissions,
    SubmissionReadRepository details,
    SubmissionJobRepository jobs,
    ProblemSetupReadRepository setups,
    ExecutionEngineRegistry engines,
    IMessageBus bus,
    IUnitOfWork unitOfWork,
    IAdvisoryLockService advisoryLocks,
    ILogger<CreateSubmissionHandler> logger
) : Mediator.ICommandHandler<CreateSubmissionCommand, Result<SubmissionDetail>>
{
    private const int MaxUnfinished = 3;
    private static readonly TimeSpan PublishTimeout = TimeSpan.FromSeconds(10);

    public async ValueTask<Result<SubmissionDetail>> Handle(
        CreateSubmissionCommand command,
        CancellationToken cancellationToken
    )
    {
        if (await setups.FindAsync(command.Slug, command.SetupId, cancellationToken) is null)
            return Result<SubmissionDetail>.NotFound("Problem setup not found.");

        if (await submissions.FindSubmitterAsync(command.Sub, cancellationToken) is not { } submitter)
            return Result<SubmissionDetail>.NotFound("Create a profile before submitting code.");

        if (!submitter.CanSubmit)
            return Result<SubmissionDetail>.Forbidden();

        Guid? pipelineId = await jobs.FindPipelineAsync(command.SetupId, engines.Names, cancellationToken);

        if (pipelineId is null)
            return Result<SubmissionDetail>.Unavailable("This language version cannot be run right now.");

        Submission submission = Submission.Create(
            submitter.Id,
            command.SetupId,
            command.Submission.Kind,
            command.Submission.SourceCode
        );

        await using (ITransactionScope transaction = await unitOfWork.BeginTransactionAsync(cancellationToken))
        {
            await advisoryLocks.AcquireUserScopedLockAsync(submitter.Id, cancellationToken);

            if ((await submissions.FindSubmitterAsync(command.Sub, cancellationToken))?.Unfinished >= MaxUnfinished)
                return Result<SubmissionDetail>.Conflict("Wait for your other submissions to finish first.");

            await submissions.AddAsync(submission, cancellationToken);
            await jobs.AddAsync(submission.Id, pipelineId.Value, cancellationToken);

            if (!await TryPublishAsync(submission.Id, cancellationToken))
                return Result<SubmissionDetail>.Unavailable("Code cannot be run right now. Try again shortly.");

            await transaction.CommitAsync(cancellationToken);
        }

        SubmissionDetail detail = (await details.FindAsync(submission.Id, command.Sub, cancellationToken))!;

        return Result<SubmissionDetail>.Created(detail, $"/api/v1/submissions/{submission.Id}");
    }

    private async Task<bool> TryPublishAsync(Guid submissionId, CancellationToken cancellationToken)
    {
        if (!bus.IsConfigured)
            return false;

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(PublishTimeout);

        try
        {
            await bus.PublishAsync(new SubmissionCreatedMessage(submissionId), TimeSpan.Zero, timeout.Token);
            return true;
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            LogNotPublished(logger, exception);
            return false;
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "A submission could not be queued.")]
    private static partial void LogNotPublished(ILogger logger, Exception exception);
}

internal sealed class CreateSubmissionValidator : AbstractValidator<CreateSubmissionCommand>
{
    public CreateSubmissionValidator()
    {
        RuleFor(command => command.Submission.Kind).IsInEnum().OverridePropertyName("Kind");

        RuleFor(command => command.Submission.SourceCode)
            .NotEmpty()
            .Must(code => code is null || Encoding.UTF8.GetByteCount(code) <= Submission.SourceCodeMaxBytes)
            .WithMessage("SourceCode must be 64 KiB or smaller.")
            .Must(code => code is null || !code.Contains('\0', StringComparison.Ordinal))
            .WithMessage("SourceCode must not contain null characters.")
            .OverridePropertyName("SourceCode");
    }
}
