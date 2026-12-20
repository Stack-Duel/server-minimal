using StackDuel.Kernel.Results;
using StackDuel.Kernel.Messaging;
using StackDuel.Server.Features.Users.Endpoints;

namespace StackDuel.Server.Features.Users.Operations.GetMyProfile;

public sealed record GetMyProfileQuery(string? Sub) : IQuery<Result<MyUserProfile>>;
