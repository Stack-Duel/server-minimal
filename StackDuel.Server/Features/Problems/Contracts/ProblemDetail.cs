using StackDuel.Server.Features.Problems.Domain.Enums;

namespace StackDuel.Server.Features.Problems.Contracts;

public sealed record ProblemDetail(
    Guid Id,
    string Slug,
    string Title,
    string Question,
    IReadOnlyList<string> Constraints,
    int Difficulty,
    DifficultyTier DifficultyTier,
    int VersionNumber,
    IReadOnlyList<string> Tags,
    IReadOnlyList<ProblemSetupSummary> Setups
);
