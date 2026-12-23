namespace StackDuel.Server.Features.Users.Contracts;

public sealed record MyUserProfile(string Username, string? Bio, string? ImageUrl, bool IsPrivate, DateTime CreatedAt);
