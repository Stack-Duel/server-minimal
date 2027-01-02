using Ardalis.Result.AspNetCore;
using Mediator;
using StackDuel.Server.Features.Submissions.Contracts;
using StackDuel.Server.Features.Submissions.Operations.CreateSubmission;
using StackDuel.Server.Features.Submissions.Operations.GetPlayerSubmissionDays;
using StackDuel.Server.Features.Submissions.Operations.GetPlayerSubmissions;
using StackDuel.Server.Features.Submissions.Operations.GetProblemSubmissions;
using StackDuel.Server.Features.Submissions.Operations.GetSubmission;
using StackDuel.Server.Features.Users;
using StackDuel.Server.Platform.Pagination;
using ResultStatus = Ardalis.Result.ResultStatus;
using ValidationError = Ardalis.Result.ValidationError;

namespace StackDuel.Server.Features.Submissions.Endpoints;

public static class SubmissionEndpoints
{
    public const string CreatePolicy = "submissions";
    public const string ReadPolicy = "submission-status";

    public static IEndpointRouteBuilder MapSubmissionEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints
            .MapPost("/problems/{slug}/setups/{setupId:guid}/submissions", CreateSubmission)
            .WithTags("Submissions")
            .RequireAuthorization()
            .RequireRateLimiting(CreatePolicy)
            .WithName("CreateSubmission")
            .WithSummary("Queues code to be run against a problem setup.")
            .WithDescription(
                """
                `Run` uses the sample tests only. `Submit` uses every test, including the hidden ones.

                The submission is returned as `Queued`. Read it again until `status` is no longer `Queued` or `Running`.
                """
            )
            .Accepts<CreateSubmissionRequest>("application/json")
            .Produces<SubmissionDetail>(StatusCodes.Status201Created)
            .Produces<IEnumerable<ValidationError>>(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        endpoints
            .MapGet("/submissions/{id:guid}", GetSubmission)
            .WithTags("Submissions")
            .RequireAuthorization()
            .RequireRateLimiting(ReadPolicy)
            .WithName("GetSubmission")
            .WithSummary("Gets one of the caller's submissions.")
            .WithDescription(
                """
                Every finished test includes its input, expected output and actual output, even the hidden ones.

                `Failed` means the code could not be run because of a problem on our side, not that it was wrong.
                """
            )
            .Produces<SubmissionDetail>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status404NotFound);

        endpoints
            .MapGet("/problems/{slug}/submissions", GetProblemSubmissions)
            .WithTags("Submissions")
            .RequireAuthorization()
            .RequireRateLimiting("api")
            .WithName("GetProblemSubmissions")
            .WithSummary("Lists the code submitted to a problem.")
            .WithDescription(
                """
                Pages newest first by default. Runs against the sample tests are left out, and so are other players with a
                private profile.

                Callers can always list their own with `mine`. Listing everyone's is forbidden until the caller has an
                accepted submission to the problem.

                - `mine`: only the caller's submissions.
                - `oldestFirst`: reverses the order.
                - `timestamp`: only includes submissions made at or before it, so results do not shift while paging.
                """
            )
            .Produces<PageResult<ProblemSubmission>>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        endpoints
            .MapGet("/users/{username}/submissions", GetPlayerSubmissions)
            .WithTags("Submissions")
            .AllowAnonymous()
            .RequireRateLimiting("api")
            .WithName("GetPlayerSubmissions")
            .WithSummary("Lists a player's submissions, newest first. Empty when the profile is private.")
            .WithDescription("Players with a private profile still see their own when they send their access token.")
            .Produces<PageResult<PlayerSubmission>>(StatusCodes.Status200OK);

        endpoints
            .MapGet("/users/{username}/submission-days", GetPlayerSubmissionDays)
            .WithTags("Submissions")
            .AllowAnonymous()
            .RequireRateLimiting("api")
            .WithName("GetPlayerSubmissionDays")
            .WithSummary("Counts a player's submissions per day over the last year. Empty when the profile is private.")
            .WithDescription("Days are in UTC, and days without submissions are left out.")
            .Produces<IReadOnlyList<SubmissionDay>>(StatusCodes.Status200OK);

        return endpoints;
    }

    private static async Task<IResult> CreateSubmission(
        string slug,
        Guid setupId,
        CreateSubmissionRequest request,
        UserContext user,
        IMediator mediator,
        CancellationToken cancellationToken
    )
    {
        if (!user.HasSubject)
            return MissingSubject();

        var result = await mediator.Send(
            new CreateSubmissionCommand(user.Sub!, slug, setupId, request),
            cancellationToken
        );

        return result.Status == ResultStatus.Created
            ? Results.Created(result.Location, result.Value)
            : result.ToMinimalApiResult();
    }

    private static async Task<IResult> GetSubmission(
        Guid id,
        UserContext user,
        IMediator mediator,
        CancellationToken cancellationToken
    ) =>
        !user.HasSubject
            ? MissingSubject()
            : (await mediator.Send(new GetSubmissionQuery(user.Sub!, id), cancellationToken)).ToMinimalApiResult();

    private static async Task<IResult> GetProblemSubmissions(
        string slug,
        [AsParameters] GetProblemSubmissionsRequest request,
        UserContext user,
        IMediator mediator,
        CancellationToken cancellationToken
    ) =>
        !user.HasSubject
            ? MissingSubject()
            : (
                await mediator.Send(
                    new GetProblemSubmissionsQuery(
                        user.Sub!,
                        slug,
                        new PageRequest(request.Page, request.Size, request.Timestamp),
                        request.Mine ?? false,
                        request.OldestFirst ?? false
                    ),
                    cancellationToken
                )
            ).ToMinimalApiResult();

    private static async Task<IResult> GetPlayerSubmissions(
        string username,
        [AsParameters] GetPlayerSubmissionsRequest request,
        UserContext user,
        IMediator mediator,
        CancellationToken cancellationToken
    ) =>
        (
            await mediator.Send(
                new GetPlayerSubmissionsQuery(
                    user.Sub,
                    username,
                    new PageRequest(request.Page, request.Size, request.Timestamp)
                ),
                cancellationToken
            )
        ).ToMinimalApiResult();

    private static async Task<IResult> GetPlayerSubmissionDays(
        string username,
        UserContext user,
        IMediator mediator,
        CancellationToken cancellationToken
    ) =>
        (
            await mediator.Send(new GetPlayerSubmissionDaysQuery(user.Sub, username), cancellationToken)
        ).ToMinimalApiResult();

    private static IResult MissingSubject() =>
        Results.Problem(statusCode: StatusCodes.Status401Unauthorized, title: "The access token has no sub claim.");
}
