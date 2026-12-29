using StackDuel.Server.Features.Problems.Domain.Enums;

namespace StackDuel.Server.Features.Problems.Contracts;

public enum ProblemSortOrder
{
    Newest,
    Oldest,
    TitleAscending,
    TitleDescending,
    DifficultyAscending,
    DifficultyDescending,
}

public sealed record ProblemFilter(
    string? Search = null,
    IReadOnlyList<string>? Tags = null,
    bool MatchAllTags = false,
    IReadOnlyList<string>? ExcludeTags = null,
    int? MinDifficulty = null,
    int? MaxDifficulty = null,
    IReadOnlyList<DifficultyTier>? Tiers = null,
    ProblemSortOrder SortOrder = ProblemSortOrder.Newest
)
{
    public string? SearchTerm => string.IsNullOrWhiteSpace(Search) ? null : Search.Trim();

    public IReadOnlyList<string> TagNames { get; } = Normalize(Tags);

    public IReadOnlyList<string> ExcludedTagNames { get; } = Normalize(ExcludeTags);

    public IReadOnlyList<DifficultyTier> TierBands { get; } = [.. (Tiers ?? []).Distinct()];

    private static IReadOnlyList<string> Normalize(IReadOnlyList<string>? tags) =>
        [
            .. (tags ?? [])
                .Select(tag => tag.Trim())
                .Where(tag => tag.Length > 0)
                .Distinct(StringComparer.OrdinalIgnoreCase),
        ];
}
