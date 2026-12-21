using StackDuel.Kernel.Messaging;
using StackDuel.Kernel.Results;
using StackDuel.Server.Features.Users.Endpoints;

namespace StackDuel.Server.Features.Users.Operations.GetPublicUserProfile;

public sealed record GetPublicUserProfileQuery(string Username) : IQuery<Result<PublicUserProfile>>;
