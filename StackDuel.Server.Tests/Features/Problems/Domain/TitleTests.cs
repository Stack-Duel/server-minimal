using StackDuel.Server.Features.Problems.Domain.Exceptions;
using StackDuel.Server.Features.Problems.Domain.ValueObjects;

namespace StackDuel.Server.Tests.Features.Problems.Domain;

public sealed class TitleTests
{
    [Fact]
    public void Title_CollapsesWhitespace()
    {
        Assert.Equal("Two Sum", new Title("  Two \t Sum ").Value);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    [InlineData(201)]
    public void Title_RejectsLengthsOutsideTheLimits(int length)
    {
        Assert.Throws<InvalidTitleException>(() => new Title(new string('a', length)));
    }
}
