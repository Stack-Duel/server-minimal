using Ardalis.Result;
using FluentValidation;
using StackDuel.Kernel.Messaging;
using StackDuel.Server.Features.Problems.Contracts;
using StackDuel.Server.Features.Problems.Domain.ValueObjects;
using StackDuel.Server.Features.Problems.Persistence;
using StackDuel.Server.Platform.Pagination;

namespace StackDuel.Server.Features.Problems.Operations.GetProblemsPageable;

public sealed record GetProblemsPageableQuery(PageRequest Page, ProblemFilter Filter)
    : IQuery<Result<PageResult<ProblemListItem>>>;

internal sealed class GetProblemsPageableHandler(ProblemReadRepository problems)
    : Mediator.IQueryHandler<GetProblemsPageableQuery, Result<PageResult<ProblemListItem>>>
{
    public async ValueTask<Result<PageResult<ProblemListItem>>> Handle(
        GetProblemsPageableQuery query,
        CancellationToken cancellationToken
    )
    {
        ProblemPage page = await problems.GetPublishedPageAsync(query.Page, query.Filter, cancellationToken);

        return Result<PageResult<ProblemListItem>>.Success(
            new PageResult<ProblemListItem>(
                [.. page.Rows.Select(ToListItem)],
                page.Total,
                query.Page.Page,
                query.Page.Size
            )
        );
    }

    private static ProblemListItem ToListItem(ProblemListRow row) =>
        new(
            row.Id,
            row.Slug,
            row.Title,
            row.Difficulty,
            new Difficulty(row.Difficulty).Tier,
            row.VersionNumber,
            row.Tags
        );
}

internal sealed class GetProblemsPageableValidator : AbstractValidator<GetProblemsPageableQuery>
{
    public GetProblemsPageableValidator()
    {
        RuleFor(query => query.Filter.MinDifficulty)
            .InclusiveBetween(Difficulty.MinValue, Difficulty.MaxValue)
            .When(query => query.Filter.MinDifficulty.HasValue)
            .OverridePropertyName("MinDifficulty");

        RuleFor(query => query.Filter.MaxDifficulty)
            .InclusiveBetween(Difficulty.MinValue, Difficulty.MaxValue)
            .When(query => query.Filter.MaxDifficulty.HasValue)
            .OverridePropertyName("MaxDifficulty");

        RuleFor(query => query.Filter)
            .Must(filter => filter.MinDifficulty <= filter.MaxDifficulty)
            .When(filter => filter.Filter.MinDifficulty.HasValue && filter.Filter.MaxDifficulty.HasValue)
            .WithMessage("MinDifficulty cannot be greater than MaxDifficulty.")
            .OverridePropertyName("MinDifficulty");

        RuleFor(query => query.Filter.Search)
            .MaximumLength(MaxSearchLength)
            .OverridePropertyName("Search");

        RuleFor(query => query.Filter.TagNames)
            .Must(tags => tags.Count <= MaxTags)
            .WithMessage($"No more than {MaxTags} tags can be requested at once.")
            .OverridePropertyName("Tags");

        RuleForEach(query => query.Filter.TagNames).MaximumLength(Tag.MaxLength).OverridePropertyName("Tags");

        RuleFor(query => query.Filter.ExcludedTagNames)
            .Must(tags => tags.Count <= MaxTags)
            .WithMessage($"No more than {MaxTags} tags can be excluded at once.")
            .OverridePropertyName("ExcludeTags");

        RuleForEach(query => query.Filter.ExcludedTagNames)
            .MaximumLength(Tag.MaxLength)
            .OverridePropertyName("ExcludeTags");

        RuleFor(query => query.Filter)
            .Must(filter => !filter.TagNames.Intersect(filter.ExcludedTagNames, StringComparer.OrdinalIgnoreCase).Any())
            .WithMessage("A tag cannot be both required and excluded.")
            .OverridePropertyName("ExcludeTags");
    }

    private const int MaxTags = 25;

    private const int MaxSearchLength = 100;
}
