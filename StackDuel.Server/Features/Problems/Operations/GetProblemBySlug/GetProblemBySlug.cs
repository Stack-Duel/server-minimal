using Ardalis.Result;
using StackDuel.Kernel.Messaging;
using StackDuel.Server.Features.Problems.Contracts;
using StackDuel.Server.Features.Problems.Domain.ValueObjects;
using StackDuel.Server.Features.Problems.Persistence;

namespace StackDuel.Server.Features.Problems.Operations.GetProblemBySlug;

public sealed record GetProblemBySlugQuery(string Slug) : IQuery<Result<ProblemDetail>>;

internal sealed class GetProblemBySlugHandler(ProblemReadRepository problems, ProblemSetupReadRepository setups)
    : Mediator.IQueryHandler<GetProblemBySlugQuery, Result<ProblemDetail>>
{
    public async ValueTask<Result<ProblemDetail>> Handle(
        GetProblemBySlugQuery query,
        CancellationToken cancellationToken
    )
    {
        ProblemDetailRow? row = await problems.FindPublishedBySlugAsync(query.Slug, cancellationToken);

        if (row is null)
            return Result<ProblemDetail>.NotFound();

        var tags = await problems.GetTagNamesAsync(row.Id, cancellationToken);
        var constraints = await problems.GetConstraintsAsync(row.VersionId, cancellationToken);
        var currentSetups = await setups.GetCurrentAsync(row.VersionId, cancellationToken);

        return Result<ProblemDetail>.Success(
            new ProblemDetail(
                row.Id,
                row.Slug,
                row.Title,
                row.Question,
                [.. constraints.Select(constraint => constraint.Text)],
                row.Difficulty,
                new Difficulty(row.Difficulty).Tier,
                row.VersionNumber,
                tags,
                currentSetups
            )
        );
    }
}
