using StackDuel.Server.Features.Problems.Domain.Enums;

namespace StackDuel.Server.Features.Problems.Contracts;

public sealed record ProblemListItem(
    Guid Id,
    string Slug,
    string Title,
    int Difficulty,
    DifficultyTier DifficultyTier,
    int VersionNumber,
    IReadOnlyList<string> Tags
);
