using Ardalis.Result.AspNetCore;
using Mediator;
using Microsoft.AspNetCore.RateLimiting;
using StackDuel.Server.Features.Users;
using StackDuel.Server.Features.Users.Contracts;
using StackDuel.Server.Features.Users.Operations.GetMyProfile;
using StackDuel.Server.Features.Users.Operations.GetPublicUserProfile;
using StackDuel.Server.Features.Users.Operations.UpdateMyVisibility;
using StackDuel.Server.Features.Users.Operations.UpsertMyProfile;
using ValidationError = Ardalis.Result.ValidationError;

namespace StackDuel.Server.Features.Users.Endpoints;

public static class UserEndpoints
{
    public static IEndpointRouteBuilder MapUserEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var users = endpoints.MapGroup("/users").WithTags("Users").RequireRateLimiting("api");

        users
            .MapGet("/{username}", GetPublicProfile)
            .AllowAnonymous()
            .WithName("GetPublicUserProfile")
            .Produces<PublicUserProfile>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        var me = endpoints.MapGroup("/me").WithTags("Users").RequireAuthorization().RequireRateLimiting("api");

        me.MapGet("/", GetMyProfile)
            .WithName("GetMyProfile")
            .Produces<MyUserProfile>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        me.MapPut("/", UpsertMyProfile)
            .WithName("UpsertMyProfile")
            .Accepts<UpsertMyProfileRequest>("application/json")
            .Produces<MyUserProfile>(StatusCodes.Status200OK)
            .Produces<IEnumerable<ValidationError>>(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        me.MapPut("/visibility", UpdateMyVisibility)
            .WithName("UpdateMyVisibility")
            .Accepts<UpdateMyVisibilityRequest>("application/json")
            .Produces<MyUserProfile>(StatusCodes.Status200OK)
            .Produces<IEnumerable<ValidationError>>(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        return endpoints;
    }

    private static async Task<IResult> GetPublicProfile(
        string username,
        IMediator mediator,
        CancellationToken cancellationToken
    )
    {
        return string.IsNullOrWhiteSpace(username)
            ? Results.Problem(statusCode: StatusCodes.Status404NotFound, title: "Profile not found.")
            : (await mediator.Send(new GetPublicUserProfileQuery(username), cancellationToken)).ToMinimalApiResult();
    }

    private static async Task<IResult> GetMyProfile(
        UserContext user,
        IMediator mediator,
        CancellationToken cancellationToken
    )
    {
        return !user.HasSubject
            ? Results.Problem(
                statusCode: StatusCodes.Status401Unauthorized,
                title: "The access token has no sub claim."
            )
            : (await mediator.Send(new GetMyProfileQuery(user.Sub), cancellationToken)).ToMinimalApiResult();
    }

    private static async Task<IResult> UpsertMyProfile(
        UpsertMyProfileRequest request,
        UserContext user,
        IMediator mediator,
        CancellationToken cancellationToken
    )
    {
        return !user.HasSubject
            ? Results.Problem(
                statusCode: StatusCodes.Status401Unauthorized,
                title: "The access token has no sub claim."
            )
            : (
                await mediator.Send(new UpsertMyProfileCommand(user.Sub, request), cancellationToken)
            ).ToMinimalApiResult();
    }

    private static async Task<IResult> UpdateMyVisibility(
        UpdateMyVisibilityRequest request,
        UserContext user,
        IMediator mediator,
        CancellationToken cancellationToken
    )
    {
        return !user.HasSubject
            ? Results.Problem(
                statusCode: StatusCodes.Status401Unauthorized,
                title: "The access token has no sub claim."
            )
            : (
                await mediator.Send(new UpdateMyVisibilityCommand(user.Sub, request), cancellationToken)
            ).ToMinimalApiResult();
    }
}
