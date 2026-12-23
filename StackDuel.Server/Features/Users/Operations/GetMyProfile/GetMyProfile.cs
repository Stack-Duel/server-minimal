using Ardalis.Result;
using StackDuel.Kernel.Messaging;
using StackDuel.Server.Features.Users.Contracts;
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

        MyUserProfile? profile = await users.FindMyProfileAsync(query.Sub, cancellationToken);

        return profile is null ? Result<MyUserProfile>.NotFound() : Result<MyUserProfile>.Success(profile);
    }
}
