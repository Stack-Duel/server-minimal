using System.Text.Json;
using StackDuel.Server.Features.Problems.Domain.Enums;

namespace StackDuel.Server.Features.Problems.Contracts;

public sealed record ProblemSetupDetail(
    Guid Id,
    string Language,
    string LanguageVersion,
    int VersionNumber,
    string StarterCode,
    TestType TestType,
    string? EntryPoint,
    CodeSignature? Signature,
    string? ProvidedCode,
    IReadOnlyList<SampleTestCase> SampleTestCases
);

public sealed record CodeSignature(
    IReadOnlyList<CustomType> Types,
    IReadOnlyList<TypedName> Parameters,
    string? ReturnType,
    IReadOnlyList<MethodSignature>? Methods
);

public sealed record CustomType(
    string Name,
    ValueEncoding Encoding,
    IReadOnlyList<TypedName> Fields,
    IReadOnlyList<MethodSignature> Methods
);

public sealed record MethodSignature(string Name, IReadOnlyList<TypedName> Parameters, string ReturnType);

public sealed record TypedName(string Name, string Type);

public sealed record SampleTestCase(string Name, JsonElement Input, JsonElement ExpectedOutput);
