namespace StackDuel.Server.Features.Users.Contracts;

public sealed record PublicUserProfile(string Username, string? Bio, string? ImageUrl, DateTime CreatedAt);
