using Ardalis.Result.AspNetCore;
using Mediator;
using StackDuel.Server.Features.Languages.Contracts;
using StackDuel.Server.Features.Languages.Operations.GetLanguages;

namespace StackDuel.Server.Features.Languages.Endpoints;

public static class LanguageEndpoints
{
    public static IEndpointRouteBuilder MapLanguageEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints
            .MapGroup("/languages")
            .WithTags("Languages")
            .RequireRateLimiting("api")
            .MapGet("/", GetLanguages)
            .AllowAnonymous()
            .WithName("GetLanguages")
            .WithSummary("Lists the languages a player can know, each with its versions, newest first.")
            .Produces<IReadOnlyList<LanguageDetail>>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        return endpoints;
    }

    private static async Task<IResult> GetLanguages(IMediator mediator, CancellationToken cancellationToken) =>
        (await mediator.Send(new GetLanguagesQuery(), cancellationToken)).ToMinimalApiResult();
}
