using Ardalis.Result;
using StackDuel.Kernel.Messaging;
using StackDuel.Server.Features.Submissions.Contracts;
using StackDuel.Server.Features.Submissions.Persistence;

namespace StackDuel.Server.Features.Submissions.Operations.GetSubmission;

public sealed record GetSubmissionQuery(string Sub, Guid Id) : IQuery<Result<SubmissionDetail>>;

internal sealed class GetSubmissionHandler(SubmissionReadRepository submissions)
    : Mediator.IQueryHandler<GetSubmissionQuery, Result<SubmissionDetail>>
{
    public async ValueTask<Result<SubmissionDetail>> Handle(
        GetSubmissionQuery query,
        CancellationToken cancellationToken
    )
    {
        SubmissionDetail? submission = await submissions.FindAsync(query.Id, query.Sub, cancellationToken);

        return submission is null ? Result<SubmissionDetail>.NotFound() : Result<SubmissionDetail>.Success(submission);
    }
}
