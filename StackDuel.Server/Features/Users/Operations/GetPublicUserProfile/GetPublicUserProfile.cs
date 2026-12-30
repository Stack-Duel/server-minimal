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
        UserProfile? profile = await users.FindProfileByUsernameAsync(query.Username, cancellationToken);

        if (profile is null)
            return Result<PublicUserProfile>.NotFound();

        return Result<PublicUserProfile>.Success(
            new PublicUserProfile(
                profile.Username,
                profile.IsPrivate ? null : profile.Bio,
                profile.IsPrivate ? null : profile.ImageUrl,
                profile.IsPrivate,
                profile.CreatedAt
            )
        );
    }
}
