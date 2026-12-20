using StackDuel.Kernel.Results;
using StackDuel.Kernel.Messaging;
using StackDuel.Server.Features.Users.Endpoints;

namespace StackDuel.Server.Features.Users.Operations.UpsertMyProfile;

public sealed record UpsertMyProfileCommand(string? Sub, UpsertMyProfileRequest Profile)
    : ICommand<Result<MyUserProfile>>;
