namespace StackDuel.Server.Features.Users.Contracts;

/// <summary>
/// The profile anyone can see. Private profiles still return this; <see cref="IsPrivate"/> tells clients that
/// <see cref="Bio"/>, <see cref="ImageUrl"/> and owner-only details (game history, stats) are withheld.
/// </summary>
public sealed record PublicUserProfile(
    string Username,
    string? Bio,
    string? ImageUrl,
    bool IsPrivate,
    DateTime CreatedAt
);
