using System.Text.Json;
using StackDuel.Server.Features.Problems.Generation;
using StackDuel.Server.Features.TestGeneration;
using StackDuel.Server.Tests.Features.Execution.Programs;

namespace StackDuel.Server.Tests.Features.TestGeneration;

public sealed class InputScriptProgramTests
{
    private const string PythonGenerator = """
        def generate(random, nums):
            return [[random.between(-5, 1000000) for _ in nums] + random.shuffle(nums) + [random.choice(nums)]]
        """;

    private const string JavaScriptGenerator = """
        function generate(random, nums) {
          return [[...nums.map(() => random.between(-5, 1000000)), ...random.shuffle(nums), random.choice(nums)]];
        }
        """;

    [Theory]
    [InlineData("python", PythonGenerator, 42)]
    [InlineData("javascript", JavaScriptGenerator, 42)]
    [InlineData("python", PythonGenerator, long.MinValue)]
    [InlineData("javascript", JavaScriptGenerator, long.MinValue)]
    public async Task DrawsTheSameNumbersAsTheServer(string language, string code, long seed)
    {
        const long index = InputScriptProgram.StreamOffset + 7;
        int[] nums = [1, 2, 3, 4, 5, 6];

        ProgramRun run = await RunAsync(language, code, isGenerator: true, $"[[{string.Join(',', nums)}]]", seed);

        SeededRandom random = new(seed, index);
        long[] drawn = [.. nums.Select(_ => random.Between(-5, 1_000_000))];
        int[] shuffled = [.. nums];

        for (int last = shuffled.Length - 1; last > 0; last--)
        {
            int other = (int)random.Between(0, last);
            (shuffled[last], shuffled[other]) = (shuffled[other], shuffled[last]);
        }

        Assert.Equal(
            [.. drawn, .. shuffled.Select(number => (long)number), nums[random.Index(nums.Length)]],
            JsonElement.Parse(run.Result!)[0][0].EnumerateArray().Select(number => number.GetInt64())
        );
    }

    [Theory]
    [InlineData("python", "def is_valid(n):\n    return n > 2")]
    [InlineData("javascript", "const isValid = (n) => n > 2;")]
    public async Task AnswersEveryCase(string language, string code)
    {
        ProgramRun run = await RunAsync(language, code, isGenerator: false, "[1]", 0, "[3]");

        Assert.Equal([false, true], JsonElement.Parse(run.Result!).EnumerateArray().Select(each => each.GetBoolean()));
    }

    [Theory]
    [InlineData("python", "def is_valid(n):\n    return 1", false, "is_valid has to return True or False.")]
    [InlineData("javascript", "const isValid = (n) => 1;", false, "isValid has to return true or false.")]
    [InlineData("python", "def generate(random, n):\n    pass", true, "generate has to return a list of 1 values.")]
    [InlineData("javascript", "function generate() {}", true, "generate has to return a list of 1 values.")]
    [InlineData("python", "def generate(random, n):\n    return [random.between(2, 1)]", true, "not 2 and 1")]
    [InlineData("javascript", "const generate = (random) => [random.between(2, 1)];", true, "not 2 and 1")]
    public async Task ExplainsMistakes(string language, string code, bool isGenerator, string expected)
    {
        ProgramRun run = await RunAsync(language, code, isGenerator, "[1]", 0);

        Assert.NotEqual(0, run.ExitCode);
        Assert.Contains(expected, run.Errors, StringComparison.Ordinal);
    }

    private static Task<ProgramRun> RunAsync(
        string language,
        string code,
        bool isGenerator,
        string input,
        long seed,
        params string[] more
    )
    {
        InputScriptCase[] cases =
        [
            .. more.Prepend(input)
                .Select(each => new InputScriptCase(InputScriptProgram.StreamOffset + 7, JsonElement.Parse(each))),
        ];
        InputScriptPlan plan = new(code, ProgramRunner.Marker, isGenerator, IsClass: false, $"{seed}");

        return ProgramRunner.RunAsync(
            language,
            InputScriptProgram.Write(language, plan),
            JsonSerializer.Serialize(cases, InputScriptJsonContext.Default.InputScriptCaseArray)
        );
    }
}
