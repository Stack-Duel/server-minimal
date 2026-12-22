using Ardalis.Result;
using Mediator;
using StackDuel.Server.Features.Users.Endpoints;

namespace StackDuel.Server.Features.Users.Operations.GetPublicUserProfile;

internal sealed class GetPublicUserProfileHandler : IQueryHandler<GetPublicUserProfileQuery, Result<PublicUserProfile>>
{
    public ValueTask<Result<PublicUserProfile>> Handle(
        GetPublicUserProfileQuery query,
        CancellationToken cancellationToken
    ) => ValueTask.FromResult(Result<PublicUserProfile>.Unavailable("This operation is not implemented yet."));
}
