using Ardalis.Result.AspNetCore;
using Mediator;
using StackDuel.Server.Features.Submissions.Contracts;
using StackDuel.Server.Features.Submissions.Operations.CreateSubmission;
using StackDuel.Server.Features.Submissions.Operations.GetSubmission;
using StackDuel.Server.Features.Users;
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
                `output` is null for hidden tests, which only report whether they passed.

                `Failed` means the code could not be run because of a problem on our side, not that it was wrong.
                """
            )
            .Produces<SubmissionDetail>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status404NotFound);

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

    private static IResult MissingSubject() =>
        Results.Problem(statusCode: StatusCodes.Status401Unauthorized, title: "The access token has no sub claim.");
}
