using Ardalis.Result.AspNetCore;
using Mediator;
using Microsoft.OpenApi;
using StackDuel.Server.Features.Problems.Domain.Enums;
using StackDuel.Server.Features.Studio.Contracts;
using StackDuel.Server.Features.Studio.Operations;
using StackDuel.Server.Features.Users;
using StackDuel.Server.Platform.Pagination;
using ResultStatus = Ardalis.Result.ResultStatus;
using StudioPage = Ardalis.Result.Result<StackDuel.Server.Platform.Pagination.PageResult<StackDuel.Server.Features.Studio.Contracts.StudioProblemListItem>>;
using ValidationError = Ardalis.Result.ValidationError;

namespace StackDuel.Server.Features.Studio.Endpoints;

public static class StudioEndpoints
{
    public static IEndpointRouteBuilder MapStudioEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var problems = endpoints
            .MapGroup("/studio/problems")
            .WithTags("Studio")
            .RequireAuthorization()
            .RequireRateLimiting("api")
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        problems
            .MapGet("/", GetProblems)
            .WithName("GetStudioProblems")
            .WithSummary("Lists the problems the caller created, newest first.")
            .WithDescription(
                """
                Every studio endpoint needs `studio:problem:create`, and only reaches the caller's own problems.

                `status` is Draft, Published, Archived, Pending or Failed.
                """
            )
            .Produces<PageResult<StudioProblemListItem>>(StatusCodes.Status200OK)
            .Produces<IEnumerable<ValidationError>>(StatusCodes.Status400BadRequest)
            .AddOpenApiOperationTransformer(
                (operation, _, _) =>
                {
                    foreach (var parameter in (operation.Parameters ?? []).OfType<OpenApiParameter>())
                        parameter.Required = false;

                    return Task.CompletedTask;
                }
            );

        problems
            .MapPost("/", CreateProblem)
            .WithName("CreateProblem")
            .WithSummary("Creates a draft problem.")
            .Accepts<SaveProblemRequest>("application/json")
            .Produces<StudioProblemDetail>(StatusCodes.Status201Created)
            .Produces<IEnumerable<ValidationError>>(StatusCodes.Status400BadRequest);

        problems
            .MapGet("/{problemId:guid}", GetProblem)
            .WithName("GetStudioProblem")
            .WithSummary("Gets the working copy of a problem, including changes that are not published.")
            .Produces<StudioProblemDetail>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status404NotFound);

        problems
            .MapPut("/{problemId:guid}", UpdateProblem)
            .WithName("UpdateProblem")
            .WithSummary("Saves the working copy of a problem.")
            .WithDescription(
                """
                Changes to the question and difficulty of a published problem stay hidden until it is published again.
                Changes to the title and tags show right away.
                """
            )
            .Accepts<SaveProblemRequest>("application/json")
            .Produces<StudioProblemDetail>(StatusCodes.Status200OK)
            .Produces<IEnumerable<ValidationError>>(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        problems
            .MapPost("/{problemId:guid}/archive", ArchiveProblem)
            .WithName("ArchiveProblem")
            .WithSummary("Hides a problem from players.")
            .Produces<StudioProblemDetail>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        problems
            .MapPost("/{problemId:guid}/restore", RestoreProblem)
            .WithName("RestoreProblem")
            .WithSummary("Brings an archived problem back, published if it was published before.")
            .Produces<StudioProblemDetail>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        return endpoints;
    }

    private static async Task<IResult> GetProblems(
        [AsParameters] GetStudioProblemsRequest request,
        UserContext user,
        IMediator mediator,
        CancellationToken cancellationToken
    )
    {
        if (!user.HasSubject)
            return MissingSubject();

        ProblemStatus? status = Enum.GetValues<ProblemStatus>()
            .Cast<ProblemStatus?>()
            .FirstOrDefault(each => string.Equals($"{each}", request.Status, StringComparison.OrdinalIgnoreCase));

        if (!string.IsNullOrWhiteSpace(request.Status) && status is null)
        {
            return StudioPage
                .Invalid(new ValidationError("status", $"'{request.Status}' is not a problem status."))
                .ToMinimalApiResult();
        }

        GetStudioProblemsQuery query = new(
            user.Sub!,
            new PageRequest(request.Page, request.Size, request.Timestamp),
            request.Search,
            status
        );

        return (await mediator.Send(query, cancellationToken)).ToMinimalApiResult();
    }

    private static async Task<IResult> CreateProblem(
        SaveProblemRequest request,
        UserContext user,
        IMediator mediator,
        CancellationToken cancellationToken
    )
    {
        if (!user.HasSubject)
            return MissingSubject();

        var result = await mediator.Send(new CreateProblemCommand(user.Sub!, request), cancellationToken);

        return result.Status == ResultStatus.Created
            ? Results.Created(result.Location, result.Value)
            : result.ToMinimalApiResult();
    }

    private static async Task<IResult> GetProblem(
        Guid problemId,
        UserContext user,
        IMediator mediator,
        CancellationToken cancellationToken
    ) =>
        !user.HasSubject
            ? MissingSubject()
            : (
                await mediator.Send(new GetStudioProblemQuery(user.Sub!, problemId), cancellationToken)
            ).ToMinimalApiResult();

    private static async Task<IResult> UpdateProblem(
        Guid problemId,
        SaveProblemRequest request,
        UserContext user,
        IMediator mediator,
        CancellationToken cancellationToken
    ) =>
        !user.HasSubject
            ? MissingSubject()
            : (
                await mediator.Send(new UpdateProblemCommand(user.Sub!, problemId, request), cancellationToken)
            ).ToMinimalApiResult();

    private static Task<IResult> ArchiveProblem(
        Guid problemId,
        UserContext user,
        IMediator mediator,
        CancellationToken cancellationToken
    ) => SetArchived(problemId, true, user, mediator, cancellationToken);

    private static Task<IResult> RestoreProblem(
        Guid problemId,
        UserContext user,
        IMediator mediator,
        CancellationToken cancellationToken
    ) => SetArchived(problemId, false, user, mediator, cancellationToken);

    private static async Task<IResult> SetArchived(
        Guid problemId,
        bool isArchived,
        UserContext user,
        IMediator mediator,
        CancellationToken cancellationToken
    ) =>
        !user.HasSubject
            ? MissingSubject()
            : (
                await mediator.Send(new SetProblemArchivedCommand(user.Sub!, problemId, isArchived), cancellationToken)
            ).ToMinimalApiResult();

    private static IResult MissingSubject() =>
        Results.Problem(statusCode: StatusCodes.Status401Unauthorized, title: "The access token has no sub claim.");
}
