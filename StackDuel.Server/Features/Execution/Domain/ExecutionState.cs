using System.Text.Json;
using System.Text.Json.Serialization;
using StackDuel.Server.Features.Execution.Engines;

namespace StackDuel.Server.Features.Execution.Domain;

internal sealed record RunOutput(
    EngineRunStatus Status,
    string? Result,
    string? Stdout,
    string? Stderr,
    string? CompileOutput,
    int? RuntimeMs,
    int? MemoryKb
);

internal sealed record TestRun(Guid TestCaseId, string Token, RunOutput? Output = null);

internal sealed record ExecutionState(string? Marker, IReadOnlyList<TestRun> Runs)
{
    public static readonly ExecutionState Empty = new(null, []);
}

[JsonSourceGenerationOptions(
    JsonSerializerDefaults.Web,
    UseStringEnumConverter = true,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
)]
[JsonSerializable(typeof(ExecutionState))]
internal sealed partial class ExecutionStateJsonContext : JsonSerializerContext;
