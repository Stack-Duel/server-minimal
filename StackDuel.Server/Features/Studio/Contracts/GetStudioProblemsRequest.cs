using Microsoft.AspNetCore.Mvc;

namespace StackDuel.Server.Features.Studio.Contracts;

public sealed class GetStudioProblemsRequest
{
    [FromQuery(Name = "page")]
    public int? Page { get; init; }

    [FromQuery(Name = "size")]
    public int? Size { get; init; }

    [FromQuery(Name = "timestamp")]
    public DateTime? Timestamp { get; init; }

    [FromQuery(Name = "search")]
    public string? Search { get; init; }

    [FromQuery(Name = "status")]
    public string? Status { get; init; }
}
