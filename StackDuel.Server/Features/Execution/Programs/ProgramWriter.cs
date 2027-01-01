using StackDuel.Server.Features.Problems.Domain.Enums;

namespace StackDuel.Server.Features.Execution.Programs;

internal static class ProgramWriter
{
    public static string Write(ProgramSource source, string playerCode, string marker)
    {
        if (source.TestType == TestType.Stdio)
            return playerCode;

        return source.Language switch
        {
            "javascript" => ScriptProgram.WriteJavaScript(source, playerCode, marker),
            "python" => ScriptProgram.WritePython(source, playerCode, marker),
            "java" => JavaProgram.Write(source, playerCode, marker),
            "cpp" => CppProgram.Write(source, playerCode, marker),
            _ => throw new UnsupportedProgramException($"{source.Language} programs cannot be run yet."),
        };
    }
}
