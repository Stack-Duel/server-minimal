namespace StackDuel.Server.Features.Execution.Programs;

internal static class ProgramOutput
{
    private const int ResultMaxLength = 131072;
    private const int LogMaxLength = 8192;

    public static (string? Result, string? Logs) Split(string? stdout, string? marker)
    {
        if (stdout is null)
            return (null, null);

        if (marker is null)
            return (Clean(stdout, ResultMaxLength), null);

        int at = stdout.LastIndexOf(marker, StringComparison.Ordinal);

        if (at < 0)
            return (null, Log(stdout));

        string logs = stdout[..at];

        if (logs.EndsWith('\n'))
            logs = logs[..^1];

        return (Clean(stdout[(at + marker.Length)..].TrimEnd('\n'), ResultMaxLength), Log(logs));
    }

    public static string? Log(string? text) => string.IsNullOrEmpty(text) ? null : Clean(text, LogMaxLength);

    private static string Clean(string text, int maxLength)
    {
        if (text.Length > maxLength)
            text = text[..(char.IsHighSurrogate(text[maxLength - 1]) ? maxLength - 1 : maxLength)];

        return text.Replace("\0", "", StringComparison.Ordinal);
    }
}
