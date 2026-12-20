using Mediator;
using StackDuel.Kernel.Results;
using StackDuel.Server.Features.Users.Endpoints;

namespace StackDuel.Server.Features.Users.Operations.GetMyProfile;

public sealed class GetMyProfileHandler : IQueryHandler<GetMyProfileQuery, Result<MyUserProfile>>
{
    public ValueTask<Result<MyUserProfile>> Handle(GetMyProfileQuery query, CancellationToken cancellationToken) =>
        ValueTask.FromResult(
            string.IsNullOrWhiteSpace(query.Sub)
                ? Result<MyUserProfile>.Unauthorized("The validated access token has no sub claim.")
                : Result<MyUserProfile>.NotImplemented()
        );
}
