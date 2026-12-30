using System.CommandLine;
using Spectre.Console;
using Spectre.Console.Testing;

namespace StackDuel.DbMigrator.Tests.Commands;

internal sealed class ConsoleScope : IDisposable
{
    private readonly IAnsiConsole _original = AnsiConsole.Console;
    private readonly TestConsole _console = new TestConsole().Width(500);

    public ConsoleScope() => AnsiConsole.Console = _console;

    public string Output => _console.Output;

    public void Answer(string answer)
    {
        _console.Interactive();
        _console.Input.PushTextWithEnter(answer);
    }

    public static Task<int> RunAsync(Command command, params string[] args) =>
        command
            .Parse(args)
            .InvokeAsync(
                new InvocationConfiguration { EnableDefaultExceptionHandler = false },
                TestContext.Current.CancellationToken
            );

    public void Dispose()
    {
        AnsiConsole.Console = _original;
        _console.Dispose();
    }
}
