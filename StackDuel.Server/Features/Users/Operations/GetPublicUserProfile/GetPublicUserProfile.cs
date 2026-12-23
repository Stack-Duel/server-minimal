using Ardalis.Result;
using StackDuel.Kernel.Messaging;
using StackDuel.Server.Features.Users.Contracts;
using StackDuel.Server.Features.Users.Persistence;

namespace StackDuel.Server.Features.Users.Operations.GetPublicUserProfile;

public sealed record GetPublicUserProfileQuery(string Username) : IQuery<Result<PublicUserProfile>>;

internal sealed class GetPublicUserProfileHandler(UserReadRepository users)
    : Mediator.IQueryHandler<GetPublicUserProfileQuery, Result<PublicUserProfile>>
{
    public async ValueTask<Result<PublicUserProfile>> Handle(
        GetPublicUserProfileQuery query,
        CancellationToken cancellationToken
    )
    {
        PublicUserProfile? profile = await users.FindPublicProfileAsync(query.Username, cancellationToken);

        return profile is null ? Result<PublicUserProfile>.NotFound() : Result<PublicUserProfile>.Success(profile);
    }
}
