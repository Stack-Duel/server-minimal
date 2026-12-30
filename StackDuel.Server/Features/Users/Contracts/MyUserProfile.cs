using StackDuel.Server.Features.Users.Domain.Entities;

namespace StackDuel.Server.Features.Users.Contracts;

public sealed record MyUserProfile(
    string Username,
    string? Bio,
    string? ImageUrl,
    bool IsPrivate,
    DateTime CreatedAt,
    DateTime? UsernameChangeableAt,
    bool IsSetupComplete
)
{
    internal static MyUserProfile From(User user) =>
        new(
            user.Username.Value,
            user.Bio?.Value,
            user.ImageUrl?.Value,
            user.IsPrivate,
            user.CreatedAt,
            user.UsernameChangeableAt,
            user.SetupCompletedAt is not null
        );
}
