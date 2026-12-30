using StackDuel.Server.Features.Problems.Domain.Enums;
using StackDuel.Server.Features.Problems.Domain.Exceptions;
using StackDuel.Server.Features.Problems.Domain.ValueObjects;

namespace StackDuel.Server.Tests.Features.Problems.Domain;

public sealed class DifficultyTests
{
    [Theory]
    [InlineData(DifficultyTier.Beginner, 0, 200)]
    [InlineData(DifficultyTier.Easy, 201, 500)]
    [InlineData(DifficultyTier.Intermediate, 501, 1000)]
    [InlineData(DifficultyTier.Advanced, 1001, 2000)]
    [InlineData(DifficultyTier.Expert, 2001, 4000)]
    public void Tier_MatchesItsBandAtBothEnds(DifficultyTier tier, int minimum, int maximum)
    {
        Assert.Equal(minimum, DifficultyBand.MinimumFor(tier));
        Assert.Equal(maximum, DifficultyBand.MaximumFor(tier));
        Assert.Equal(tier, new Difficulty(minimum).Tier);
        Assert.Equal(tier, new Difficulty(maximum).Tier);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(4001)]
    public void Difficulty_RejectsValuesOutsideTheLimits(int value)
    {
        Assert.Throws<InvalidDifficultyException>(() => new Difficulty(value));
    }

    [Fact]
    public void ToString_ShowsTheValueAndTier()
    {
        Assert.Equal("300 (Easy)", new Difficulty(300).ToString());
    }
}
