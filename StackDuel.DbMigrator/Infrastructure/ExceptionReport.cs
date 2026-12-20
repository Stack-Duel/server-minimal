using Spectre.Console;

namespace StackDuel.DbMigrator.Infrastructure;

internal static class ExceptionReport
{
    private const int MaxStackFrames = 12;

    public static void Render(Exception exception, string header)
    {
        Panel panel = new Panel(Body(exception))
        {
            Header = new PanelHeader($"[red]{Markup.Escape(header)}[/]"),
            Border = BoxBorder.Rounded,
            BorderStyle = new Style(Color.Red),
            Expand = true,
        };

        AnsiConsole.Write(panel);
    }

    private static Markup Body(Exception exception)
    {
        List<string> lines = [];

        for (Exception? current = exception; current is not null; current = current.InnerException)
        {
            string prefix = ReferenceEquals(current, exception) ? string.Empty : "caused by ";

            lines.Add(
                $"[bold red]{Markup.Escape(prefix + current.GetType().Name)}[/] " + Markup.Escape(current.Message)
            );
        }

        lines.AddRange(StackFrames(exception));

        return new Markup(string.Join(Environment.NewLine, lines));
    }

    private static IEnumerable<string> StackFrames(Exception exception)
    {
        if (string.IsNullOrWhiteSpace(exception.StackTrace))
            yield break;

        yield return string.Empty;

        string[] frames = exception.StackTrace.Split(
            Environment.NewLine,
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries
        );

        foreach (string frame in frames.Take(MaxStackFrames))
            yield return $"[grey39]{Markup.Escape(frame)}[/]";

        if (frames.Length > MaxStackFrames)
            yield return $"[grey39]... {frames.Length - MaxStackFrames} more frame(s)[/]";
    }
}
