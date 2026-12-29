using StackDuel.Server.Features.Problems.Domain.ValueObjects;

namespace StackDuel.Server.Tests.Features.Problems.Domain;

public sealed class SlugTests
{
    [Theory]
    [InlineData("Two Sum", "two-sum")]
    [InlineData("Don't Panic", "dont-panic")]
    [InlineData("Don\u2019t Panic", "dont-panic")]
    [InlineData("'Quoted' Title", "quoted-title")]
    [InlineData("Read/Write: Part 2", "read-write-part-2")]
    public void FromTitle_BuildsAReadableSlug(string title, string expected)
    {
        Assert.Equal(expected, Slug.FromTitle(new Title(title)).Value);
    }
}
