using Microsoft.AspNetCore.Mvc;

namespace StackDuel.Server.Features.Problems.Contracts;

public sealed class GetProblemsRequest
{
    [FromQuery(Name = "page")]
    public int? Page { get; init; }

    [FromQuery(Name = "size")]
    public int? Size { get; init; }

    [FromQuery(Name = "timestamp")]
    public DateTime? Timestamp { get; init; }

    [FromQuery(Name = "search")]
    public string? Search { get; init; }

    [FromQuery(Name = "tags")]
    public string[]? Tags { get; init; }

    [FromQuery(Name = "matchAllTags")]
    public bool? MatchAllTags { get; init; }

    [FromQuery(Name = "excludeTags")]
    public string[]? ExcludeTags { get; init; }

    [FromQuery(Name = "minDifficulty")]
    public int? MinDifficulty { get; init; }

    [FromQuery(Name = "maxDifficulty")]
    public int? MaxDifficulty { get; init; }

    [FromQuery(Name = "tier")]
    public string[]? Tier { get; init; }

    [FromQuery(Name = "orderBy")]
    public string? OrderBy { get; init; }
}
