using StackDuel.Server.Features.Execution.Engines;

namespace StackDuel.Server.Tests.Features.Execution.Programs;

internal sealed class LocalEngine : IExecutionEngine
{
    private readonly Dictionary<string, EngineRunResult> _results = [];

    public string Name => "judge0";

    public bool IsConfigured => true;

    public int RunCount => _results.Count;

    public async Task<IReadOnlyList<string>> SubmitAsync(
        IReadOnlyList<EngineRun> runs,
        CancellationToken cancellationToken
    )
    {
        var results = await Task.WhenAll(runs.Select(RunAsync));

        foreach (EngineRunResult result in results)
            _results[result.Token] = result;

        return [.. results.Select(result => result.Token)];
    }

    public Task<IReadOnlyList<EngineRunResult>> GetResultsAsync(
        IReadOnlyList<string> tokens,
        CancellationToken cancellationToken
    ) => Task.FromResult<IReadOnlyList<EngineRunResult>>([.. tokens.Select(token => _results[token])]);

    private static async Task<EngineRunResult> RunAsync(EngineRun run)
    {
        string language = run.Runtime == "102" ? "javascript" : "python";
        (int exitCode, string output, string errors) = await ProgramRunner.ExecuteAsync(
            language,
            run.SourceCode,
            run.Input
        );

        return new EngineRunResult(
            $"{Guid.NewGuid()}",
            exitCode == 0 ? EngineRunStatus.Finished : EngineRunStatus.RuntimeError,
            output,
            errors,
            null,
            1,
            1
        );
    }
}
