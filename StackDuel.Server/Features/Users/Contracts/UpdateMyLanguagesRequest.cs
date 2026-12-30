namespace StackDuel.Server.Features.Users.Contracts;

public sealed record UpdateMyLanguagesRequest(IReadOnlyList<string>? Languages);
