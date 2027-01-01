namespace StackDuel.Server.Features.Execution.Engines;

internal sealed class ExecutionEngineRegistry(IEnumerable<IExecutionEngine> engines)
{
    private readonly Dictionary<string, IExecutionEngine> _engines = engines
        .Where(engine => engine.IsConfigured)
        .ToDictionary(engine => engine.Name, StringComparer.Ordinal);

    public string[] Names => [.. _engines.Keys];

    public IExecutionEngine? Find(string name) => _engines.GetValueOrDefault(name);
}
