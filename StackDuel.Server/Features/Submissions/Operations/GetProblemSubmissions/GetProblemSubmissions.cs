using Ardalis.Result;
using StackDuel.Kernel.Messaging;
using StackDuel.Server.Features.Submissions.Contracts;
using StackDuel.Server.Features.Submissions.Persistence;
using StackDuel.Server.Platform.Pagination;

namespace StackDuel.Server.Features.Submissions.Operations.GetProblemSubmissions;

public sealed record GetProblemSubmissionsQuery(string Sub, string Slug, PageRequest Page, bool Mine, bool OldestFirst)
    : IQuery<Result<PageResult<ProblemSubmission>>>;

internal sealed class GetProblemSubmissionsHandler(SubmissionHistoryRepository history)
    : Mediator.IQueryHandler<GetProblemSubmissionsQuery, Result<PageResult<ProblemSubmission>>>
{
    public async ValueTask<Result<PageResult<ProblemSubmission>>> Handle(
        GetProblemSubmissionsQuery query,
        CancellationToken cancellationToken
    )
    {
        if (!query.Mine && !await history.HasSolvedAsync(query.Sub, query.Slug, cancellationToken))
            return Result<PageResult<ProblemSubmission>>.Forbidden();

        return Result<PageResult<ProblemSubmission>>.Success(
            await history.GetForProblemAsync(query, cancellationToken)
        );
    }
}
