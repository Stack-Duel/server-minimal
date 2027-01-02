using System.Diagnostics;
using StackDuel.Server.Features.Execution.Programs;

namespace StackDuel.Server.Tests.Features.Execution.Programs;

internal sealed record ProgramRun(int ExitCode, string? Result, string? Logs, string Errors);

internal static class ProgramRunner
{
    public const string Marker = "result-marker:";

    private static readonly CancellationToken Token = TestContext.Current.CancellationToken;

    public static async Task<ProgramRun> RunAsync(string language, string source, string input)
    {
        (int exitCode, string output, string errors) = await ExecuteAsync(language, source, input);
        (string? result, string? logs) = ProgramOutput.Split(output, Marker);

        return new ProgramRun(exitCode, result, logs, errors);
    }

    public static async Task<(int ExitCode, string Output, string Errors)> ExecuteAsync(
        string language,
        string source,
        string input
    )
    {
        SkipWithoutTools(language);

        string directory = Directory.CreateTempSubdirectory("stackduel-program-").FullName;

        try
        {
            string file = Path.Combine(
                directory,
                language switch
                {
                    "javascript" => "main.js",
                    "python" => "main.py",
                    "java" => "Main.java",
                    _ => "main.cpp",
                }
            );
            await File.WriteAllTextAsync(file, source, Token);

            (string Command, string[] Arguments) run = language switch
            {
                "javascript" => ("node", ["main.js"]),
                "python" => ("python3", ["main.py"]),
                "java" => ("java", ["-cp", ".", "Main"]),
                _ => (Path.Combine(directory, "main"), []),
            };
            (string Command, string[] Arguments)? compile = language switch
            {
                "java" => ("javac", ["Main.java"]),
                "cpp" => ("g++", ["-std=c++17", "-o", "main", "main.cpp"]),
                _ => null,
            };

            if (compile is { } step)
            {
                (int exitCode, _, string errors) = await StartAsync(directory, step.Command, step.Arguments, "");

                if (exitCode != 0)
                    return (exitCode, "", errors);
            }

            return await StartAsync(directory, run.Command, run.Arguments, input);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private static void SkipWithoutTools(string language)
    {
        string tool = language switch
        {
            "javascript" => "node",
            "python" => "python3",
            "java" => "javac",
            _ => "g++",
        };
        bool isInstalled = (Environment.GetEnvironmentVariable("PATH") ?? "")
            .Split(Path.PathSeparator)
            .Any(directory => File.Exists(Path.Combine(directory, tool)));
        bool isCi = Environment.GetEnvironmentVariable("CI") is not null;

        Assert.SkipUnless(isInstalled || isCi, $"{tool} is not installed.");
    }

    private static async Task<(int ExitCode, string Output, string Errors)> StartAsync(
        string directory,
        string command,
        string[] arguments,
        string input
    )
    {
        ProcessStartInfo start = new(command, arguments)
        {
            WorkingDirectory = directory,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = System.Text.Encoding.UTF8,
            StandardInputEncoding = new System.Text.UTF8Encoding(false),
        };
        start.Environment["LC_ALL"] = "C";

        using Process process = Process.Start(start)!;
        var output = process.StandardOutput.ReadToEndAsync(Token);
        var errors = process.StandardError.ReadToEndAsync(Token);

        try
        {
            await process.StandardInput.WriteAsync(input);
            process.StandardInput.Close();
        }
        catch (IOException) { }

        await process.WaitForExitAsync(Token);

        return (process.ExitCode, await output, await errors);
    }
}
