namespace StackDuel.Server.Features.Users.Contracts;

public sealed record UpsertMyProfileRequest(string Username, string? Bio = null, string? ImageUrl = null);
