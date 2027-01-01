using Microsoft.AspNetCore.Mvc;
using StackDuel.Server.Features.Submissions.Domain.Enums;

namespace StackDuel.Server.Features.Submissions.Contracts;

public sealed class GetProblemSubmissionsRequest
{
    [FromQuery(Name = "page")]
    public int? Page { get; init; }

    [FromQuery(Name = "size")]
    public int? Size { get; init; }

    [FromQuery(Name = "timestamp")]
    public DateTime? Timestamp { get; init; }

    [FromQuery(Name = "mine")]
    public bool? Mine { get; init; }

    [FromQuery(Name = "oldestFirst")]
    public bool? OldestFirst { get; init; }
}

public sealed class GetPlayerSubmissionsRequest
{
    [FromQuery(Name = "page")]
    public int? Page { get; init; }

    [FromQuery(Name = "size")]
    public int? Size { get; init; }

    [FromQuery(Name = "timestamp")]
    public DateTime? Timestamp { get; init; }
}

public sealed record ProblemSubmission(
    Guid Id,
    string Username,
    SubmissionStatus Status,
    string Language,
    string LanguageVersion,
    string SourceCode,
    int? RuntimeMs,
    int? MemoryKb,
    DateTime CreatedAt
);

public sealed record PlayerSubmission(
    Guid Id,
    string ProblemSlug,
    string ProblemTitle,
    SubmissionStatus Status,
    string Language,
    string LanguageVersion,
    DateTime CreatedAt
);

public sealed record SubmissionDay(DateOnly Date, int Count);
