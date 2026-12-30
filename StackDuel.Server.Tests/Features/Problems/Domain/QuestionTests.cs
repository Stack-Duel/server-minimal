using StackDuel.Server.Features.Problems.Domain.Exceptions;
using StackDuel.Server.Features.Problems.Domain.ValueObjects;

namespace StackDuel.Server.Tests.Features.Problems.Domain;

public sealed class QuestionTests
{
    [Theory]
    [InlineData(50)]
    [InlineData(10000)]
    public void Question_AcceptsLengthsWithinTheLimits(int length)
    {
        string value = new('a', length);

        Assert.Equal(value, new Question(value).Value);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(49)]
    [InlineData(10001)]
    public void Question_RejectsLengthsOutsideTheLimits(int length)
    {
        Assert.Throws<InvalidQuestionException>(() => new Question(new string('a', length)));
    }

    [Fact]
    public void Question_RejectsWhitespace()
    {
        Assert.Throws<InvalidQuestionException>(() => new Question(new string(' ', 60)));
    }
}
