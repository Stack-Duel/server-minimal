namespace StackDuel.Server.Features.Users.Contracts;

// The profile anyone can see. Private profiles still return this; IsPrivate tells clients that
// Bio, ImageUrl and owner-only details (game history, stats) are withheld.
public sealed record PublicUserProfile(
    string Username,
    string? Bio,
    string? ImageUrl,
    bool IsPrivate,
    DateTime CreatedAt
);
