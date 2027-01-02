using Ardalis.Result;
using StackDuel.Kernel.Domain;
using StackDuel.Kernel.Messaging;
using StackDuel.Server.Features.Studio.Contracts;
using StackDuel.Server.Features.Studio.Persistence;

namespace StackDuel.Server.Features.Studio.Operations;

public sealed record UpdateProblemCommand(string Sub, Guid ProblemId, SaveProblemRequest Problem)
    : ICommand<Result<StudioProblemDetail>>;

internal sealed class UpdateProblemHandler(
    StudioAuthorRepository authors,
    StudioProblemRepository problems,
    IUnitOfWork unitOfWork
) : Mediator.ICommandHandler<UpdateProblemCommand, Result<StudioProblemDetail>>
{
    public async ValueTask<Result<StudioProblemDetail>> Handle(
        UpdateProblemCommand command,
        CancellationToken cancellationToken
    )
    {
        if (await authors.FindIdAsync(command.Sub, cancellationToken) is not { } authorId)
            return Result<StudioProblemDetail>.Forbidden();

        if (await problems.FindAsync(authorId, command.ProblemId, cancellationToken) is null)
            return Result<StudioProblemDetail>.NotFound();

        var (content, _, errors) = StudioProblemMapping.Read(command.Problem);

        if (content is null)
            return Result<StudioProblemDetail>.Invalid(errors);

        await using ITransactionScope transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);

        if (!await problems.TryUpdateAsync(command.ProblemId, content, authorId, cancellationToken))
            return Result<StudioProblemDetail>.Conflict(
                "This problem cannot be edited while archived or being checked."
            );

        await problems.ReplaceTagsAsync(command.ProblemId, content.Tags, authorId, cancellationToken);
        StudioProblemRow row = (await problems.FindAsync(authorId, command.ProblemId, cancellationToken))!;
        await transaction.CommitAsync(cancellationToken);

        return Result<StudioProblemDetail>.Success(row.ToDetail());
    }
}
