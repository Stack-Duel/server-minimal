using StackDuel.Server.Features.Execution.Persistence;
using StackDuel.Server.Features.Problems.Generation;

namespace StackDuel.Server.Features.TestGeneration;

internal sealed record InputScript(
    string Language,
    string SourceCode,
    string EngineRuntime,
    int CpuTimeLimitMs,
    int MemoryLimitKb
);

internal sealed record TestGenerationSource(
    ExecutionSetup Setup,
    string ReferenceCode,
    InputSpecification Inputs,
    InputScript? Generator,
    InputScript? Check,
    IReadOnlyList<WrittenTest> WrittenTests
);

internal sealed record WrittenTest(string Name, string Input, string ExpectedOutput);

internal sealed record GeneratedTest(string Input, string ExpectedOutput);

internal sealed class TestGenerationException(string message) : Exception(message);
