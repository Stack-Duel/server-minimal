using StackDuel.Server.Features.Problems.Domain.Exceptions;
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

    [Fact]
    public void FromTitle_RejectsATitleWithoutLettersOrDigits()
    {
        Assert.Throws<InvalidSlugException>(() => Slug.FromTitle(new Title("???")));
    }

    [Theory]
    [InlineData("")]
    [InlineData("Two-Sum")]
    [InlineData("two--sum")]
    [InlineData("two sum")]
    public void Slug_RejectsInvalidValues(string value)
    {
        Assert.Throws<InvalidSlugException>(() => new Slug(value));
    }

    [Fact]
    public void Slug_RejectsValuesOverTheLimit()
    {
        Assert.Throws<InvalidSlugException>(() => new Slug(new string('a', 201)));
    }
}
