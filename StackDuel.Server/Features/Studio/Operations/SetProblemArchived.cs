using Ardalis.Result;
using StackDuel.Kernel.Messaging;
using StackDuel.Server.Features.Studio.Contracts;
using StackDuel.Server.Features.Studio.Persistence;

namespace StackDuel.Server.Features.Studio.Operations;

public sealed record SetProblemArchivedCommand(string Sub, Guid ProblemId, bool IsArchived)
    : ICommand<Result<StudioProblemDetail>>;

internal sealed class SetProblemArchivedHandler(StudioAuthorRepository authors, StudioProblemRepository problems)
    : Mediator.ICommandHandler<SetProblemArchivedCommand, Result<StudioProblemDetail>>
{
    public async ValueTask<Result<StudioProblemDetail>> Handle(
        SetProblemArchivedCommand command,
        CancellationToken cancellationToken
    )
    {
        if (await authors.FindAsync(command.Sub, cancellationToken) is not { } author)
            return Result<StudioProblemDetail>.Forbidden();

        if (await problems.FindAsync(author, command.ProblemId, cancellationToken) is null)
            return Result<StudioProblemDetail>.NotFound();

        bool isChanged = command.IsArchived
            ? await problems.TryArchiveAsync(command.ProblemId, author.Id, cancellationToken)
            : await problems.TryRestoreAsync(command.ProblemId, author.Id, cancellationToken);

        if (!isChanged)
        {
            return Result<StudioProblemDetail>.Conflict(
                command.IsArchived
                    ? "This problem is already archived or still being checked."
                    : "Only an archived problem can be restored."
            );
        }

        StudioProblemRow row = (await problems.FindAsync(author, command.ProblemId, cancellationToken))!;

        return Result<StudioProblemDetail>.Success(row.ToDetail());
    }
}
