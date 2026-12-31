namespace StackDuel.Server.Features.Execution.Engines;

internal sealed record EngineRun(
    string Runtime,
    string SourceCode,
    string Input,
    int CpuTimeLimitMs,
    int MemoryLimitKb
);

internal enum EngineRunStatus
{
    Pending,
    Finished,
    CompileError,
    RuntimeError,
    TimeLimitExceeded,
    EngineError,
}

internal sealed record EngineRunResult(
    string Token,
    EngineRunStatus Status,
    string? Stdout,
    string? Stderr,
    string? CompileOutput,
    int? RuntimeMs,
    int? MemoryKb
);

internal interface IExecutionEngine
{
    string Name { get; }

    bool IsConfigured { get; }

    Task<IReadOnlyList<string>> SubmitAsync(IReadOnlyList<EngineRun> runs, CancellationToken cancellationToken);

    Task<IReadOnlyList<EngineRunResult>> GetResultsAsync(
        IReadOnlyList<string> tokens,
        CancellationToken cancellationToken
    );
}

internal sealed class EngineException(string message, bool isTransient, Exception? inner = null)
    : Exception(message, inner)
{
    public bool IsTransient { get; } = isTransient;
}
