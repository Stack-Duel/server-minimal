using StackDuel.Server.Features.Execution.Programs;
using StackDuel.Server.Features.Problems.Domain.Enums;

namespace StackDuel.Server.Tests.Features.Execution.Programs;

public sealed class OutputTests
{
    [Theory]
    [InlineData("[0, 1]", "[0,1]", true)]
    [InlineData("[0, 1]", "[1,0]", false)]
    [InlineData("[0, 1]", "[0]", false)]
    [InlineData("3", "3.0000000001", true)]
    [InlineData("0.3", "0.30000000000000004", true)]
    [InlineData("3", "4", false)]
    [InlineData("9007199254740993", "9007199254740992", false)]
    [InlineData("true", "1", false)]
    [InlineData("true", "false", false)]
    [InlineData("null", "null", true)]
    [InlineData("\"a\"", "\"A\"", false)]
    [InlineData("{\"a\": 1, \"b\": 2}", "{\"b\":2,\"a\":1}", true)]
    [InlineData("{\"a\": 1}", "{\"b\":1}", false)]
    [InlineData("1", "NaN", false)]
    [InlineData("\"a\"", "\"\\ud800\"", false)]
    [InlineData("1", null, false)]
    public void ComparesReturnedValues(string expected, string? actual, bool matches) =>
        Assert.Equal(matches, OutputComparer.Matches(TestType.Function, expected, actual));

    [Theory]
    [InlineData("\"5\\n\"", "5", true)]
    [InlineData("\"5\\n6\\n\"", "5  \r\n6\r\n\n", true)]
    [InlineData("\"5\"", " 5", false)]
    [InlineData("\"5\"", "", false)]
    public void ComparesPrintedText_IgnoringTrailingSpace(string expected, string actual, bool matches) =>
        Assert.Equal(matches, OutputComparer.Matches(TestType.Stdio, expected, actual));

    [Theory]
    [InlineData("\nM:[1]\n", "[1]", null)]
    [InlineData("hello\n\nM:[1]\n", "[1]", "hello\n")]
    [InlineData("M:fake\n\nM:2\n", "2", "M:fake\n")]
    [InlineData("only logs", null, "only logs")]
    [InlineData(null, null, null)]
    public void SplitsLogsFromTheResult(string? stdout, string? result, string? logs) =>
        Assert.Equal((result, logs), ProgramOutput.Split(stdout, "M:"));

    [Fact]
    public void WithoutAMarker_EverythingIsTheResult() => Assert.Equal(("5\n", null), ProgramOutput.Split("5\n", null));

    [Fact]
    public void RemovesNullCharacters_AndNeverCutsACharacterInHalf()
    {
        Assert.Equal("ab", ProgramOutput.Log("a\0b"));

        string log = ProgramOutput.Log(new string('a', 8191) + "😀")!;

        Assert.Equal(8191, log.Length);
    }
}
