using Mediator;
using StackDuel.Kernel.Results;
using StackDuel.Server.Features.Users.Endpoints;

namespace StackDuel.Server.Features.Users.Operations.GetPublicUserProfile;

public sealed class GetPublicUserProfileHandler : IQueryHandler<GetPublicUserProfileQuery, Result<PublicUserProfile>>
{
    public ValueTask<Result<PublicUserProfile>> Handle(
        GetPublicUserProfileQuery query,
        CancellationToken cancellationToken
    ) => ValueTask.FromResult(Result<PublicUserProfile>.NotImplemented());
}
