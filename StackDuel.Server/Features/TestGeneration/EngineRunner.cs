using StackDuel.Server.Features.Execution.Engines;

namespace StackDuel.Server.Features.TestGeneration;

internal static class EngineRunner
{
    private const int MaxPolls = 120;

    private static readonly TimeSpan _pollDelay = TimeSpan.FromSeconds(1);

    public static async Task<IReadOnlyList<EngineRunResult>> RunAsync(
        IExecutionEngine engine,
        IReadOnlyList<EngineRun> runs,
        CancellationToken cancellationToken
    )
    {
        var tokens = await engine.SubmitAsync(runs, cancellationToken);
        Dictionary<string, EngineRunResult> finished = new(StringComparer.Ordinal);

        for (int poll = 0; poll < MaxPolls; poll++)
        {
            string[] pending = [.. tokens.Where(token => !finished.ContainsKey(token))];

            foreach (EngineRunResult result in await engine.GetResultsAsync(pending, cancellationToken))
            {
                if (result.Status == EngineRunStatus.EngineError)
                    throw new EngineException($"{engine.Name} could not finish a run: {result.Stderr}", true);

                if (result.Status != EngineRunStatus.Pending)
                    finished[result.Token] = result;
            }

            if (finished.Count == tokens.Count)
                return [.. tokens.Select(token => finished[token])];

            await Task.Delay(_pollDelay, cancellationToken);
        }

        throw new EngineException($"{engine.Name} took too long to finish.", isTransient: true);
    }
}
