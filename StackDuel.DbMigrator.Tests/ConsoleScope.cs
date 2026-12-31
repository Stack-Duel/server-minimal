using Spectre.Console;
using Spectre.Console.Testing;

namespace StackDuel.DbMigrator.Tests;

internal sealed class ConsoleScope : IDisposable
{
    private readonly IAnsiConsole _original = AnsiConsole.Console;
    private readonly TestConsole _console = new TestConsole().Width(500);

    public ConsoleScope() => AnsiConsole.Console = _console;

    public string Output => _console.Output;

    public static Task<int> RunAsync(params string[] args) =>
        StackDuelMigrator.Create().RunAsync(args, TestContext.Current.CancellationToken);

    public void Dispose()
    {
        AnsiConsole.Console = _original;
        _console.Dispose();
    }
}
