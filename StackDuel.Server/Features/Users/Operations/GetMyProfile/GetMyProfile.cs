using Ardalis.Result;
using StackDuel.Kernel.Messaging;
using StackDuel.Server.Features.Users.Contracts;
using StackDuel.Server.Features.Users.Domain.Entities;
using StackDuel.Server.Features.Users.Persistence;

namespace StackDuel.Server.Features.Users.Operations.GetMyProfile;

public sealed record GetMyProfileQuery(string? Sub) : IQuery<Result<MyUserProfile>>;

internal sealed class GetMyProfileHandler(UserReadRepository users)
    : Mediator.IQueryHandler<GetMyProfileQuery, Result<MyUserProfile>>
{
    public async ValueTask<Result<MyUserProfile>> Handle(GetMyProfileQuery query, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(query.Sub))
            return Result<MyUserProfile>.Unauthorized();

        UserProfile? profile = await users.FindProfileBySubAsync(query.Sub, cancellationToken);

        if (profile is null)
            return Result<MyUserProfile>.NotFound();

        return Result<MyUserProfile>.Success(
            new MyUserProfile(
                profile.Username,
                profile.Bio,
                profile.ImageUrl,
                profile.IsPrivate,
                profile.CreatedAt,
                profile.UsernameLastChangedAt?.AddDays(User.MaxDaysUntilUsernameChange),
                profile.SetupCompletedAt is not null
            )
        );
    }
}
