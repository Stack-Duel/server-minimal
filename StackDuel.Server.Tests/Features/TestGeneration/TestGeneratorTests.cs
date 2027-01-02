using StackDuel.Server.Features.Execution.Persistence;
using StackDuel.Server.Features.Execution.Programs;
using StackDuel.Server.Features.Problems.Contracts;
using StackDuel.Server.Features.Problems.Domain.Enums;
using StackDuel.Server.Features.Problems.Domain.ValueObjects;
using StackDuel.Server.Features.Problems.Generation;
using StackDuel.Server.Features.TestGeneration;
using StackDuel.Server.Tests.Features.Execution.Programs;

namespace StackDuel.Server.Tests.Features.TestGeneration;

public sealed class TestGeneratorTests
{
    private const string Double = "def solve(n):\n    return n * 2";

    private static readonly CancellationToken Token = TestContext.Current.CancellationToken;

    [Fact]
    public async Task KeepsEachPossibleInputOnce()
    {
        var tests = await GenerateAsync(Source(Double));

        Assert.Equal(
            [("[1]", "2"), ("[2]", "4"), ("[4]", "8"), ("[5]", "10")],
            tests.Select(test => (test.Input, test.ExpectedOutput)).Order()
        );
    }

    [Theory]
    [InlineData("python", "113", "def solve(n):\n    return n * 2")]
    [InlineData("javascript", "102", "const solve = (n) => n * 2;")]
    public async Task RunsReferencesInDifferentLanguages(string language, string runtime, string code)
    {
        TestGenerationSource source = Source(code);
        ExecutionSetup setup = source.Setup with
        {
            EngineRuntime = runtime,
            Program = source.Setup.Program with { Language = language },
        };

        Assert.Equal(4, (await GenerateAsync(source with { Setup = setup })).Count);
    }

    [Fact]
    public async Task StartsEachInputWithFreshState()
    {
        const string code = "calls = []\ndef solve(n):\n    calls.append(n)\n    return n * 2 * len(calls)";

        var tests = await GenerateAsync(Source(code));

        Assert.Equal(["10", "2", "4", "8"], tests.Select(test => test.ExpectedOutput).Order());
    }

    [Fact]
    public async Task LeavesOutInputsTheCheckRefuses()
    {
        var tests = await GenerateAsync(Source(Double) with { Check = Script("def is_valid(n):\n    return n > 2") });

        Assert.Equal(["[4]", "[5]"], tests.Select(test => test.Input).Order());
    }

    [Theory]
    [InlineData(
        "def solve(n):\n    return n",
        "The reference solution returned 3 for the test 'Three', which expects 6."
    )]
    [InlineData("def solve(n):\n    return n.missing", "The reference solution failed:")]
    [InlineData("def solve(n):\n    return float('nan')", "a value like NaN")]
    public async Task RefusesAWrongReference(string code, string expected) =>
        Assert.Contains(expected, await FailureAsync(Source(code)), StringComparison.Ordinal);

    [Theory]
    [InlineData("def is_valid(n):\n    return n != 3", "The input check refused the test 'Three'.")]
    [InlineData("def is_valid(n):\n    return n == 3", "The input check refused")]
    [InlineData("def is_valid(n):\n    return None", "is_valid has to return True or False.")]
    public async Task ExplainsAProblemWithTheCheck(string code, string expected)
    {
        TestGenerationSource source = Source(Double) with { Check = Script(code) };
        source = source with { Inputs = source.Inputs with { Constraints = [Limit(1, 1000)] } };

        Assert.Contains(expected, await FailureAsync(source), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("def generate(random, n):\n    return [9]", "The generator made an input that is not allowed.")]
    [InlineData(
        "import time\ndef generate(random, n):\n    return [time.time_ns() % 5 + 1]",
        "The generator made different inputs for the same seed."
    )]
    public async Task ExplainsAProblemWithTheGenerator(string code, string expected) =>
        Assert.Contains(
            expected,
            await FailureAsync(Source(Double) with { Generator = Script(code) }),
            StringComparison.Ordinal
        );

    [Fact]
    public async Task RefusesAWrittenTestThatBreaksAConstraint()
    {
        TestGenerationSource source = Source(Double) with { WrittenTests = [new("Big", "[50]", "100")] };

        Assert.Equal(
            "The input of the test 'Big' is not allowed. 'n' breaks a constraint: `1 <= n <= 5`",
            await FailureAsync(source)
        );
    }

    private static Task<IReadOnlyList<GeneratedTest>> GenerateAsync(TestGenerationSource source) =>
        new TestGenerator(new LocalEngine(), source).GenerateAsync(7, 30, Token);

    private static async Task<string> FailureAsync(TestGenerationSource source) =>
        (await Assert.ThrowsAsync<TestGenerationException>(() => GenerateAsync(source))).Message;

    private static InputScript Script(string code) => new("python", code, "113", 5000, 256000);

    private static ProblemConstraint Limit(decimal minimum, decimal maximum) =>
        new("value", "n", minimum, maximum, null, null);

    private static TestGenerationSource Source(string code)
    {
        TypedName[] parameters = [new("n", "integer")];
        ProgramSource program = new("python", TestType.Function, "solve", parameters, "integer", [], []);

        return new TestGenerationSource(
            new ExecutionSetup(program, "113", 5000, 256000),
            code,
            new InputSpecification(TestType.Function, parameters, [], [], [Limit(1, 5)]),
            Generator: null,
            Check: null,
            [new("Three", "[3]", "6")]
        );
    }
}
