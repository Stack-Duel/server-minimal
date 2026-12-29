namespace StackDuel.Server.Features.Users.Persistence;

internal sealed record UserProfile(
    string Username,
    string? Bio,
    string? ImageUrl,
    bool IsPrivate,
    DateTime CreatedAt,
    DateTime? UsernameLastChangedAt,
    DateTime? SetupCompletedAt
);
