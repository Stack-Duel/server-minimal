using System.Text.Json.Serialization;
using StackDuel.Server.Features.Problems.Domain.Enums;
using StackDuel.Server.Platform.Pagination;

namespace StackDuel.Server.Features.Studio.Contracts;

public sealed record SaveProblemRequest(string? Title, string? Question, int? Difficulty, IReadOnlyList<string>? Tags);

public sealed record StudioProblemListItem(
    Guid Id,
    string Slug,
    string Title,
    ProblemStatus Status,
    int Difficulty,
    DifficultyTier DifficultyTier,
    bool HasUnpublishedChanges,
    string? Author,
    IReadOnlyList<string> Tags,
    IReadOnlyList<string> Languages,
    DateTime CreatedAt,
    DateTime? UpdatedAt
);

public sealed record StudioProblemDetail(
    Guid Id,
    string Slug,
    string Title,
    string Question,
    ProblemStatus Status,
    int Difficulty,
    DifficultyTier DifficultyTier,
    bool HasUnpublishedChanges,
    int? PublishedVersion,
    string? Author,
    IReadOnlyList<string> Tags,
    DateTime CreatedAt,
    DateTime? UpdatedAt
);

[JsonSerializable(typeof(SaveProblemRequest))]
[JsonSerializable(typeof(StudioProblemDetail))]
[JsonSerializable(typeof(PageResult<StudioProblemListItem>))]
internal sealed partial class StudioJsonContext : JsonSerializerContext;
