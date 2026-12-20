namespace StackDuel.DbMigrator.Tests;

internal sealed class EnvironmentVariableScope : IDisposable
{
    private readonly string _name;
    private readonly string? _original;

    public EnvironmentVariableScope(string name, string? value)
    {
        _name = name;
        _original = Environment.GetEnvironmentVariable(name);

        Environment.SetEnvironmentVariable(name, value);
    }

    public void Dispose() => Environment.SetEnvironmentVariable(_name, _original);
}
