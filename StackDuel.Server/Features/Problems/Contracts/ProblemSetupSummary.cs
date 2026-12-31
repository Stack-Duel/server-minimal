namespace StackDuel.Server.Features.Problems.Contracts;

public sealed record ProblemSetupSummary(Guid Id, string Language, string LanguageName, string LanguageVersion);
