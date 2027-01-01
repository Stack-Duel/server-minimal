using Ardalis.Result;
using StackDuel.Kernel.Messaging;
using StackDuel.Server.Features.Submissions.Contracts;
using StackDuel.Server.Features.Submissions.Persistence;
using StackDuel.Server.Platform.Pagination;

namespace StackDuel.Server.Features.Submissions.Operations.GetPlayerSubmissions;

public sealed record GetPlayerSubmissionsQuery(string? Sub, string Username, PageRequest Page)
    : IQuery<Result<PageResult<PlayerSubmission>>>;

internal sealed class GetPlayerSubmissionsHandler(SubmissionHistoryRepository history)
    : Mediator.IQueryHandler<GetPlayerSubmissionsQuery, Result<PageResult<PlayerSubmission>>>
{
    public async ValueTask<Result<PageResult<PlayerSubmission>>> Handle(
        GetPlayerSubmissionsQuery query,
        CancellationToken cancellationToken
    ) => Result<PageResult<PlayerSubmission>>.Success(await history.GetForPlayerAsync(query, cancellationToken));
}
