using StackDuel.Server.Features.Problems.Contracts;
using StackDuel.Server.Features.Problems.Domain.Enums;
using StackDuel.Server.Features.Problems.Domain.Exceptions;
using StackDuel.Server.Features.Problems.Persistence;
using StackDuel.Server.Features.Problems.Domain.ValueObjects;

namespace StackDuel.Server.Tests.Features.Problems;

public sealed class ProblemFilterTests
{
    [Fact]
    public void DefaultsToNewestWithNoFilters()
    {
        ProblemFilter filter = new();

        Assert.Null(filter.SearchTerm);
        Assert.Empty(filter.TagNames);
        Assert.Empty(filter.TierBands);
        Assert.Equal(ProblemSortOrder.Newest, filter.SortOrder);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void TreatsBlankSearchTermsAsAbsent(string search)
    {
        Assert.Null(new ProblemFilter(search).SearchTerm);
    }

    [Fact]
    public void TrimsTheSearchTerm()
    {
        Assert.Equal("two sum", new ProblemFilter("  two sum  ").SearchTerm);
    }

    [Fact]
    public void TrimsAndDeduplicatesTags()
    {
        ProblemFilter filter = new(Tags: [" arrays ", "Arrays", "ARRAYS", "", "dp"]);

        Assert.Equal(["arrays", "dp"], filter.TagNames);
    }

    [Fact]
    public void DeduplicatesTiers()
    {
        ProblemFilter filter = new(Tiers: [DifficultyTier.Easy, DifficultyTier.Easy, DifficultyTier.Expert]);

        Assert.Equal([DifficultyTier.Easy, DifficultyTier.Expert], filter.TierBands);
    }
}

public sealed class DifficultyBandTests
{
    [Theory]
    [InlineData(DifficultyTier.Beginner, 0, 200)]
    [InlineData(DifficultyTier.Easy, 201, 500)]
    [InlineData(DifficultyTier.Intermediate, 501, 1000)]
    [InlineData(DifficultyTier.Advanced, 1001, 2000)]
    [InlineData(DifficultyTier.Expert, 2001, 4000)]
    public void BandsCoverTheTierRanges(DifficultyTier tier, int lowest, int highest)
    {
        Assert.Equal(lowest, DifficultyBand.MinimumFor(tier));
        Assert.Equal(highest, DifficultyBand.MaximumFor(tier));
    }

    [Theory]
    [InlineData(DifficultyTier.Beginner)]
    [InlineData(DifficultyTier.Easy)]
    [InlineData(DifficultyTier.Intermediate)]
    [InlineData(DifficultyTier.Advanced)]
    [InlineData(DifficultyTier.Expert)]
    public void BandBoundsAgreeWithTheDifficultyValueObject(DifficultyTier tier)
    {
        Assert.Equal(tier, new Difficulty(DifficultyBand.MinimumFor(tier)).Tier);
        Assert.Equal(tier, new Difficulty(DifficultyBand.MaximumFor(tier)).Tier);
    }
}

public sealed class TagTests
{
    [Theory]
    [InlineData("arrays", "arrays")]
    [InlineData("  Arrays  ", "arrays")]
    [InlineData("DYNAMIC_PROGRAMMING", "dynamic_programming")]
    [InlineData("two-pointers", "two-pointers")]
    [InlineData("graph2", "graph2")]
    public void NormalizesToLowercase(string input, string expected)
    {
        Assert.Equal(expected, new Tag(input).Value);
    }

    [Theory]
    [InlineData("#arrays")]
    [InlineData("two pointers")]
    [InlineData("-arrays")]
    [InlineData("arrays-")]
    [InlineData("two--pointers")]
    [InlineData("arrays!")]
    [InlineData("árvore")]
    public void RejectsAnythingThatIsNotHashtagShaped(string input)
    {
        Assert.Throws<InvalidTagException>(() => new Tag(input));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void RejectsBlankTags(string input)
    {
        Assert.Throws<InvalidTagException>(() => new Tag(input));
    }

    [Fact]
    public void RejectsTagsLongerThanTheMaximum()
    {
        Assert.Throws<InvalidTagException>(() => new Tag(new string('a', Tag.MaxLength + 1)));
    }

    [Fact]
    public void RendersWithoutAPoundSign()
    {
        Assert.Equal("arrays", new Tag("arrays").ToString());
    }
}

public sealed class TitleTests
{
    [Fact]
    public void KeepsTheAuthoredTitle()
    {
        Assert.Equal("LRU Cache", new Title("LRU Cache").Value);
    }

    [Fact]
    public void CollapsesSurroundingAndRepeatedWhitespace()
    {
        Assert.Equal("Two Sum", new Title("  Two   Sum  ").Value);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("ab")]
    public void RejectsTitlesShorterThanTheMinimum(string title)
    {
        Assert.Throws<InvalidTitleException>(() => new Title(title));
    }

    [Fact]
    public void RejectsTitlesLongerThanTheMaximum()
    {
        Assert.Throws<InvalidTitleException>(() => new Title(new string('a', Title.MaxLength + 1)));
    }
}

public sealed class SlugTests
{
    [Theory]
    [InlineData("Two Sum", "two-sum")]
    [InlineData("LRU Cache", "lru-cache")]
    [InlineData("K-th Largest Element", "k-th-largest-element")]
    [InlineData("Two Sum II", "two-sum-ii")]
    [InlineData("Valid Parentheses?", "valid-parentheses")]
    [InlineData("  Merge   Intervals  ", "merge-intervals")]
    [InlineData("Add Two Numbers (Linked List)", "add-two-numbers-linked-list")]
    [InlineData("100 Doors", "100-doors")]
    public void GeneratesTheSlugFromTheTitle(string title, string expected)
    {
        Assert.Equal(expected, Slug.FromTitle(new Title(title)).Value);
    }

    [Fact]
    public void RejectsATitleWithNothingSluggable()
    {
        Assert.Throws<InvalidSlugException>(() => Slug.FromTitle(new Title("!!!")));
    }

    [Theory]
    [InlineData("two-sum")]
    [InlineData("k-th-largest-element")]
    [InlineData("100-doors")]
    public void AcceptsAStoredSlug(string slug)
    {
        Assert.Equal(slug, new Slug(slug).Value);
    }

    [Theory]
    [InlineData("Two-Sum")]
    [InlineData("two--sum")]
    [InlineData("-two-sum")]
    [InlineData("two-sum-")]
    [InlineData("two sum")]
    [InlineData("two_sum")]
    public void RejectsAMalformedSlug(string slug)
    {
        Assert.Throws<InvalidSlugException>(() => new Slug(slug));
    }
}

public sealed class LikePatternEscapingTests
{
    [Theory]
    [InlineData("%", @"\%")]
    [InlineData("_", @"\_")]
    [InlineData(@"\", @"\\")]
    [InlineData("100%_sure", @"100\%\_sure")]
    [InlineData("two sum", "two sum")]
    public void EscapesTheMetacharactersPostgresWouldTreatAsWildcards(string term, string expected)
    {
        Assert.Equal(expected, ProblemReadRepository.EscapeLikePattern(term));
    }
}
