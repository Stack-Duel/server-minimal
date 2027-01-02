using StackDuel.Server.Features.Problems.Domain.ValueObjects;

namespace StackDuel.Server.Tests.Features.Problems.Domain;

public sealed class ProblemConstraintTests
{
    [Theory]
    [InlineData("value", "nums[i]", -1_000_000_000d, 1_000_000_000d, "`-10^9 <= nums[i] <= 10^9`")]
    [InlineData("value", "target", (double)int.MinValue, (double)int.MaxValue, "`-2^31 <= target <= 2^31 - 1`")]
    [InlineData("value", "amount", -1000d, 2500d, "`-1000 <= amount <= 2500`")]
    [InlineData("value", "ratio", 0.5, 0.5, "`ratio == 0.5`")]
    [InlineData("length", "nums", 2d, 10_000d, "`2 <= nums.length <= 10^4`")]
    [InlineData("length", "grid[i]", 9d, 9d, "`grid[i].length == 9`")]
    [InlineData("nodes", "head", 0d, 50d, "`head` has between 0 and 50 nodes.")]
    [InlineData("nodes", "head", 1d, 1d, "`head` has exactly 1 node.")]
    [InlineData("depth", "Employee", null, 4d, "`Employee` is nested at most 4 levels deep.")]
    [InlineData("calls", null, 1d, 20d, "The tests make between 1 and 20 calls.")]
    public void DescribesARange(string kind, string? subject, double? minimum, double maximum, string expected)
    {
        ProblemConstraint constraint = new(kind, subject, (decimal?)minimum, (decimal)maximum, null, null);

        Assert.Equal(expected, constraint.Text);
    }

    [Theory]
    [InlineData("lowercase_letters", "`word` contains only lowercase English letters.")]
    [InlineData("letters", "`word` contains only English letters.")]
    [InlineData("digits", "`word` contains only digits.")]
    [InlineData("letters_and_digits", "`word` contains only English letters and digits.")]
    [InlineData("letters_and_spaces", "`word` contains only English letters and spaces.")]
    public void DescribesTheAllowedCharacters(string characters, string expected)
    {
        ProblemConstraint constraint = new("characters", "word", null, null, characters, null);

        Assert.Equal(expected, constraint.Text);
    }

    [Fact]
    public void ShowsARuleAsWritten()
    {
        ProblemConstraint constraint = new("rule", null, null, null, null, "Exactly one valid pair exists.");

        Assert.Equal("Exactly one valid pair exists.", constraint.Text);
    }
}
