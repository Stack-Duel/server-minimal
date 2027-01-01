using System.Text.Json;
using System.Text.Json.Serialization;
using StackDuel.Server.Features.Submissions.Domain.Enums;
using StackDuel.Server.Platform.Pagination;

namespace StackDuel.Server.Features.Submissions.Contracts;

public sealed record CreateSubmissionRequest(SubmissionKind Kind, string SourceCode);

public sealed record SubmissionDetail(
    Guid Id,
    Guid ProblemSetupId,
    SubmissionKind Kind,
    SubmissionStatus Status,
    string? CompileOutput,
    int PassedCount,
    int TestCount,
    int? RuntimeMs,
    int? MemoryKb,
    DateTime CreatedAt,
    DateTime? CompletedAt,
    IReadOnlyList<SubmissionTestResult> Results
);

public sealed record SubmissionTestResult(
    int Position,
    TestStatus Status,
    int? RuntimeMs,
    int? MemoryKb,
    SubmissionTestOutput? Output
);

public sealed record SubmissionTestOutput(
    string Name,
    JsonElement Input,
    JsonElement ExpectedOutput,
    string? ActualOutput,
    string? Stdout,
    string? Stderr
);

public sealed record SubmissionChange(Guid SubmissionId, SubmissionStatus Status);

[JsonSerializable(typeof(CreateSubmissionRequest))]
[JsonSerializable(typeof(SubmissionDetail))]
[JsonSerializable(typeof(SubmissionChange))]
[JsonSerializable(typeof(PageResult<ProblemSubmission>))]
[JsonSerializable(typeof(PageResult<PlayerSubmission>))]
[JsonSerializable(typeof(IReadOnlyList<SubmissionDay>))]
[JsonSerializable(typeof(Guid))]
internal sealed partial class SubmissionJsonContext : JsonSerializerContext;
