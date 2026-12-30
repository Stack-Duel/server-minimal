using StackDuel.Server.Features.Problems.Domain.Exceptions;
using StackDuel.Server.Features.Problems.Domain.ValueObjects;

namespace StackDuel.Server.Tests.Features.Problems.Domain;

public sealed class TagTests
{
    [Fact]
    public void Tag_IsTrimmedAndLowercased()
    {
        Assert.Equal("two-pointers", new Tag(" Two-Pointers ").Value);
    }

    [Theory]
    [InlineData("")]
    [InlineData("two pointers")]
    [InlineData("-arrays")]
    [InlineData("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]
    public void Tag_RejectsInvalidValues(string value)
    {
        Assert.Throws<InvalidTagException>(() => new Tag(value));
    }
}
