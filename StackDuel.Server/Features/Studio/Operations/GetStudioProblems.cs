using Ardalis.Result;
using StackDuel.Kernel.Messaging;
using StackDuel.Server.Features.Problems.Domain.Enums;
using StackDuel.Server.Features.Studio.Contracts;
using StackDuel.Server.Features.Studio.Persistence;
using StackDuel.Server.Platform.Pagination;

namespace StackDuel.Server.Features.Studio.Operations;

public sealed record GetStudioProblemsQuery(string Sub, PageRequest Page, string? Search, ProblemStatus? Status)
    : IQuery<Result<PageResult<StudioProblemListItem>>>;

internal sealed class GetStudioProblemsHandler(StudioAuthorRepository authors, StudioProblemRepository problems)
    : Mediator.IQueryHandler<GetStudioProblemsQuery, Result<PageResult<StudioProblemListItem>>>
{
    public async ValueTask<Result<PageResult<StudioProblemListItem>>> Handle(
        GetStudioProblemsQuery query,
        CancellationToken cancellationToken
    )
    {
        if (await authors.FindIdAsync(query.Sub, cancellationToken) is not { } authorId)
            return Result<PageResult<StudioProblemListItem>>.Forbidden();

        var (rows, total) = await problems.GetPageAsync(
            authorId,
            query.Page,
            query.Search,
            query.Status,
            cancellationToken
        );

        return Result<PageResult<StudioProblemListItem>>.Success(
            new PageResult<StudioProblemListItem>(
                [.. rows.Select(row => row.ToListItem())],
                total,
                query.Page.Page,
                query.Page.Size
            )
        );
    }
}
