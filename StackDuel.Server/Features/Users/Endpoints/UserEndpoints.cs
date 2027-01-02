using Ardalis.Result.AspNetCore;
using Mediator;
using StackDuel.Server.Features.Languages.Contracts;
using StackDuel.Server.Features.Users.Contracts;
using StackDuel.Server.Features.Users.Operations.GetMyLanguages;
using StackDuel.Server.Features.Users.Operations.GetMyPermissions;
using StackDuel.Server.Features.Users.Operations.GetMyProfile;
using StackDuel.Server.Features.Users.Operations.GetPublicUserLanguages;
using StackDuel.Server.Features.Users.Operations.GetPublicUserProfile;
using StackDuel.Server.Features.Users.Operations.UpdateMyLanguages;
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
            .ProducesProblem(StatusCodes.Status404NotFound);

        users
            .MapGet("/{username}/languages", GetPublicLanguages)
            .AllowAnonymous()
            .WithName("GetPublicUserLanguages")
            .WithSummary("Lists a player's languages, best first. Empty when the profile is private.")
            .Produces<IReadOnlyList<LanguageSummary>>(StatusCodes.Status200OK);

        var me = endpoints.MapGroup("/me").WithTags("Users").RequireAuthorization().RequireRateLimiting("api");

        me.MapGet("/", GetMyProfile)
            .WithName("GetMyProfile")
            .Produces<MyUserProfile>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status404NotFound);

        me.MapPut("/", UpsertMyProfile)
            .WithName("UpsertMyProfile")
            .Accepts<UpsertMyProfileRequest>("application/json")
            .Produces<MyUserProfile>(StatusCodes.Status200OK)
            .Produces<IEnumerable<ValidationError>>(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status409Conflict);

        me.MapPut("/visibility", UpdateMyVisibility)
            .WithName("UpdateMyVisibility")
            .Accepts<UpdateMyVisibilityRequest>("application/json")
            .Produces<MyUserProfile>(StatusCodes.Status200OK)
            .Produces<IEnumerable<ValidationError>>(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status404NotFound);

        me.MapGet("/languages", GetMyLanguages)
            .WithName("GetMyLanguages")
            .WithSummary("Lists the caller's languages, best first.")
            .Produces<IReadOnlyList<LanguageSummary>>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status401Unauthorized);

        me.MapGet("/permissions", GetMyPermissions)
            .WithName("GetMyPermissions")
            .WithSummary("Lists what the caller is allowed to do, such as `studio:problem:create`.")
            .Produces<IReadOnlyList<string>>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status401Unauthorized);

        me.MapPut("/languages", UpdateMyLanguages)
            .WithName("UpdateMyLanguages")
            .WithSummary("Replaces the caller's languages, best first, and finishes account setup.")
            .Accepts<UpdateMyLanguagesRequest>("application/json")
            .Produces<IReadOnlyList<LanguageSummary>>(StatusCodes.Status200OK)
            .Produces<IEnumerable<ValidationError>>(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status404NotFound);

        return endpoints;
    }

    private static async Task<IResult> GetPublicLanguages(
        string username,
        IMediator mediator,
        CancellationToken cancellationToken
    ) => (await mediator.Send(new GetPublicUserLanguagesQuery(username), cancellationToken)).ToMinimalApiResult();

    private static async Task<IResult> GetMyLanguages(
        UserContext user,
        IMediator mediator,
        CancellationToken cancellationToken
    ) =>
        !user.HasSubject
            ? MissingSubject()
            : (await mediator.Send(new GetMyLanguagesQuery(user.Sub!), cancellationToken)).ToMinimalApiResult();

    private static async Task<IResult> GetMyPermissions(
        UserContext user,
        IMediator mediator,
        CancellationToken cancellationToken
    ) =>
        !user.HasSubject
            ? MissingSubject()
            : (await mediator.Send(new GetMyPermissionsQuery(user.Sub!), cancellationToken)).ToMinimalApiResult();

    private static async Task<IResult> UpdateMyLanguages(
        UpdateMyLanguagesRequest request,
        UserContext user,
        IMediator mediator,
        CancellationToken cancellationToken
    ) =>
        !user.HasSubject
            ? MissingSubject()
            : (
                await mediator.Send(new UpdateMyLanguagesCommand(user.Sub!, request), cancellationToken)
            ).ToMinimalApiResult();

    private static IResult MissingSubject() =>
        Results.Problem(statusCode: StatusCodes.Status401Unauthorized, title: "The access token has no sub claim.");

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
            ? MissingSubject()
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
            ? MissingSubject()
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
            ? MissingSubject()
            : (
                await mediator.Send(new UpdateMyVisibilityCommand(user.Sub, request), cancellationToken)
            ).ToMinimalApiResult();
    }
}
