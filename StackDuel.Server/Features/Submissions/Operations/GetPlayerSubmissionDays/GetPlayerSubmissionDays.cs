using Ardalis.Result;
using StackDuel.Kernel.Messaging;
using StackDuel.Server.Features.Submissions.Contracts;
using StackDuel.Server.Features.Submissions.Persistence;

namespace StackDuel.Server.Features.Submissions.Operations.GetPlayerSubmissionDays;

public sealed record GetPlayerSubmissionDaysQuery(string? Sub, string Username)
    : IQuery<Result<IReadOnlyList<SubmissionDay>>>;

internal sealed class GetPlayerSubmissionDaysHandler(SubmissionHistoryRepository history)
    : Mediator.IQueryHandler<GetPlayerSubmissionDaysQuery, Result<IReadOnlyList<SubmissionDay>>>
{
    public async ValueTask<Result<IReadOnlyList<SubmissionDay>>> Handle(
        GetPlayerSubmissionDaysQuery query,
        CancellationToken cancellationToken
    ) => Result<IReadOnlyList<SubmissionDay>>.Success(await history.GetDaysAsync(query, cancellationToken));
}
