using Ardalis.Result;
using Mediator;
using StackDuel.Server.Features.Users.Endpoints;

namespace StackDuel.Server.Features.Users.Operations.GetMyProfile;

internal sealed class GetMyProfileHandler : IQueryHandler<GetMyProfileQuery, Result<MyUserProfile>>
{
    public ValueTask<Result<MyUserProfile>> Handle(GetMyProfileQuery query, CancellationToken cancellationToken) =>
        ValueTask.FromResult(
            string.IsNullOrWhiteSpace(query.Sub)
                ? Result<MyUserProfile>.Unauthorized()
                : Result<MyUserProfile>.Unavailable("This operation is not implemented yet.")
        );
}
