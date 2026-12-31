using System.Text.Json.Serialization;

namespace StackDuel.Server.Features.Execution.Engines.Judge0;

internal sealed record Judge0Batch(IReadOnlyList<Judge0Submission> Submissions);

internal sealed record Judge0Submission(
    int LanguageId,
    string SourceCode,
    string Stdin,
    double CpuTimeLimit,
    double WallTimeLimit,
    int MemoryLimit
);

internal sealed record Judge0Token(string? Token);

internal sealed record Judge0Results(IReadOnlyList<Judge0Result?>? Submissions);

internal sealed record Judge0Result(
    string? Token,
    string? Stdout,
    string? Stderr,
    string? CompileOutput,
    string? Message,
    string? Time,
    double? Memory,
    Judge0Status? Status
);

internal sealed record Judge0Status(int Id);

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.SnakeCaseLower)]
[JsonSerializable(typeof(Judge0Batch))]
[JsonSerializable(typeof(List<Judge0Token>))]
[JsonSerializable(typeof(Judge0Results))]
internal sealed partial class Judge0JsonContext : JsonSerializerContext;
