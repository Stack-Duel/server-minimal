using Ardalis.Result.AspNetCore;
using Mediator;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using StackDuel.Server.Features.Problems.Contracts;
using StackDuel.Server.Features.Problems.Domain.Enums;
using StackDuel.Server.Features.Problems.Operations.GetProblemBySlug;
using StackDuel.Server.Features.Problems.Operations.GetProblemsPageable;
using StackDuel.Server.Platform.Pagination;
using ProblemsPage = Ardalis.Result.Result<StackDuel.Server.Platform.Pagination.PageResult<StackDuel.Server.Features.Problems.Contracts.ProblemListItem>>;
using ValidationError = Ardalis.Result.ValidationError;

namespace StackDuel.Server.Features.Problems.Endpoints;

public static class ProblemEndpoints
{
    public static IEndpointRouteBuilder MapProblemEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var problems = endpoints.MapGroup("/problems").WithTags("Problems").RequireRateLimiting("api");

        problems
            .MapGet("/", GetProblems)
            .AllowAnonymous()
            .WithName("GetProblems")
            .WithSummary("Lists published problems.")
            .WithDescription(
                "Pages newest first by default. `orderBy` accepts Newest, Oldest, TitleAscending, "
                    + "TitleDescending, DifficultyAscending, or DifficultyDescending. `tier` accepts Beginner, Easy, "
                    + "Intermediate, Advanced, or Expert, and repeats for several tiers. `tags` matches any of the "
                    + "given tags unless `matchAllTags` is true, and `excludeTags` removes problems carrying any of "
                    + "them. `timestamp` pins the page to "
                    + "problems published at or before it, so results do not shift while paging."
            )
            .Produces<PageResult<ProblemListItem>>(StatusCodes.Status200OK)
            .Produces<IEnumerable<ValidationError>>(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        problems
            .MapGet("/{slug}", GetProblemBySlug)
            .AllowAnonymous()
            .WithName("GetProblemBySlug")
            .WithSummary("Gets the current published version of a problem.")
            .Produces<ProblemDetail>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        return endpoints;
    }

    private static async Task<IResult> GetProblems(
        IMediator mediator,
        CancellationToken cancellationToken,
        int? page = null,
        int? size = null,
        DateTime? timestamp = null,
        string? search = null,
        [FromQuery] string[]? tags = null,
        bool matchAllTags = false,
        [FromQuery] string[]? excludeTags = null,
        int? minDifficulty = null,
        int? maxDifficulty = null,
        [FromQuery] string[]? tier = null,
        string? orderBy = null
    )
    {
        List<ValidationError> errors = [];
        var sortOrder = ParseSortOrder(orderBy, errors);
        var tiers = ParseTiers(tier, errors);

        if (errors.Count > 0)
            return ProblemsPage.Invalid(errors).ToMinimalApiResult();

        GetProblemsPageableQuery query = new(
            new PageRequest(page, size, timestamp),
            new ProblemFilter(search, tags, matchAllTags, excludeTags, minDifficulty, maxDifficulty, tiers, sortOrder)
        );

        return (await mediator.Send(query, cancellationToken)).ToMinimalApiResult();
    }

    private static async Task<IResult> GetProblemBySlug(
        string slug,
        IMediator mediator,
        CancellationToken cancellationToken
    )
    {
        return (await mediator.Send(new GetProblemBySlugQuery(slug), cancellationToken)).ToMinimalApiResult();
    }

    private static ProblemSortOrder ParseSortOrder(string? orderBy, List<ValidationError> errors)
    {
        if (string.IsNullOrWhiteSpace(orderBy))
            return ProblemSortOrder.Newest;

        if (
            !orderBy.All(char.IsAsciiDigit)
            && Enum.TryParse(orderBy, ignoreCase: true, out ProblemSortOrder sortOrder)
            && Enum.IsDefined(sortOrder)
        )
            return sortOrder;

        errors.Add(new ValidationError("orderBy", $"'{orderBy}' is not a sort order. {AllowedSortOrders}"));

        return ProblemSortOrder.Newest;
    }

    private static List<DifficultyTier> ParseTiers(string[]? tiers, List<ValidationError> errors)
    {
        List<DifficultyTier> parsed = [];

        foreach (string value in tiers ?? [])
        {
            if (string.IsNullOrWhiteSpace(value))
                continue;

            if (
                !value.All(char.IsAsciiDigit)
                && Enum.TryParse(value, ignoreCase: true, out DifficultyTier tier)
                && Enum.IsDefined(tier)
            )
                parsed.Add(tier);
            else
                errors.Add(new ValidationError("tier", $"'{value}' is not a difficulty tier. {AllowedTiers}"));
        }

        return parsed;
    }

    private static string AllowedSortOrders =>
        $"Allowed values: {string.Join(", ", Enum.GetNames<ProblemSortOrder>())}.";

    private static string AllowedTiers => $"Allowed values: {string.Join(", ", Enum.GetNames<DifficultyTier>())}.";
}
