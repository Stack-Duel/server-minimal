using StackDuel.Server.Features.Problems.Contracts;
using StackDuel.Server.Features.Problems.Domain.Enums;
using StackDuel.Server.Features.Problems.ProvidedCode;

namespace StackDuel.Server.Features.Execution.Programs;

internal sealed record ProgramType(CustomType Type, string? Source);

internal sealed record ProgramSource(
    string Language,
    TestType TestType,
    string? EntryPoint,
    IReadOnlyList<TypedName> Parameters,
    string? ReturnType,
    IReadOnlyList<MethodSignature> Methods,
    IReadOnlyList<ProgramType> Types
)
{
    public string ProvidedCode =>
        string.Join(
            "\n",
            [
                ProvidedCodeWriter.Write(
                    Language,
                    [.. Types.Where(type => type.Source is null).Select(type => type.Type)]
                ) ?? "",
                .. Types.Where(type => type.Source is not null).Select(type => type.Source!),
            ]
        );
}

internal sealed class UnsupportedProgramException(string message) : Exception(message);
