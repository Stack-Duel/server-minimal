using Ardalis.Result;
using Mediator;
using StackDuel.Server.Features.Users.Endpoints;

namespace StackDuel.Server.Features.Users.Operations.UpsertMyProfile;

internal sealed class UpsertMyProfileHandler : ICommandHandler<UpsertMyProfileCommand, Result<MyUserProfile>>
{
    public ValueTask<Result<MyUserProfile>> Handle(
        UpsertMyProfileCommand command,
        CancellationToken cancellationToken
    ) =>
        ValueTask.FromResult(
            string.IsNullOrWhiteSpace(command.Sub)
                ? Result<MyUserProfile>.Unauthorized()
                : Result<MyUserProfile>.Unavailable("This operation is not implemented yet.")
        );
}
