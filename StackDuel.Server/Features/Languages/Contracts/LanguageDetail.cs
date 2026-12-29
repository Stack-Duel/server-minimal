namespace StackDuel.Server.Features.Languages.Contracts;

public sealed record LanguageDetail(string Slug, string Name, IReadOnlyList<string> Versions);
