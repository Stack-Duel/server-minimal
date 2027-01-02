using Ardalis.Result;
using StackDuel.Kernel.Messaging;
using StackDuel.Server.Features.Studio.Contracts;
using StackDuel.Server.Features.Studio.Persistence;

namespace StackDuel.Server.Features.Studio.Operations;

public sealed record GetStudioProblemQuery(string Sub, Guid ProblemId) : IQuery<Result<StudioProblemDetail>>;

internal sealed class GetStudioProblemHandler(StudioAuthorRepository authors, StudioProblemRepository problems)
    : Mediator.IQueryHandler<GetStudioProblemQuery, Result<StudioProblemDetail>>
{
    public async ValueTask<Result<StudioProblemDetail>> Handle(
        GetStudioProblemQuery query,
        CancellationToken cancellationToken
    )
    {
        if (await authors.FindIdAsync(query.Sub, cancellationToken) is not { } authorId)
            return Result<StudioProblemDetail>.Forbidden();

        StudioProblemRow? row = await problems.FindAsync(authorId, query.ProblemId, cancellationToken);

        return row is null
            ? Result<StudioProblemDetail>.NotFound()
            : Result<StudioProblemDetail>.Success(row.ToDetail());
    }
}
