using StackDuel.Server.Platform.Pagination;

namespace StackDuel.Server.Tests.Platform;

public sealed class PageRequestTests
{
    [Fact]
    public void DefaultsToTheFirstPageAndDefaultSize()
    {
        PageRequest request = new();

        Assert.Equal(PageRequest.MinPage, request.Page);
        Assert.Equal(PageRequest.DefaultSize, request.Size);
        Assert.Equal(0, request.Offset);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void RaisesPagesBelowTheMinimum(int page)
    {
        Assert.Equal(PageRequest.MinPage, new PageRequest(page).Page);
    }

    [Fact]
    public void ClampsTheSizeToTheAllowedRange()
    {
        Assert.Equal(PageRequest.MinSize, new PageRequest(size: 0).Size);
        Assert.Equal(PageRequest.MaxSize, new PageRequest(size: PageRequest.MaxSize + 1).Size);
        Assert.Equal(25, new PageRequest(size: 25).Size);
    }

    [Fact]
    public void OffsetSkipsThePrecedingPages()
    {
        Assert.Equal(60, new PageRequest(4, 20).Offset);
    }

    [Fact]
    public void ClampsThePageToTheAllowedMaximum()
    {
        Assert.Equal(PageRequest.MaxPage, new PageRequest(int.MaxValue).Page);
    }

    [Fact]
    public void KeepsTheOffsetPositiveAtTheLastPage()
    {
        PageRequest request = new(int.MaxValue, PageRequest.MaxSize);

        Assert.True(request.Offset > 0);
        Assert.Equal((long)(PageRequest.MaxPage - 1) * PageRequest.MaxSize, request.Offset);
    }

    [Fact]
    public void DefaultsTheTimestampToNow()
    {
        DateTime before = DateTime.UtcNow;

        PageRequest request = new();

        Assert.Equal(DateTimeKind.Utc, request.Timestamp.Kind);
        Assert.InRange(request.Timestamp, before, DateTime.UtcNow);
    }

    [Fact]
    public void KeepsAnExplicitUtcTimestamp()
    {
        DateTime timestamp = new(2026, 3, 1, 12, 0, 0, DateTimeKind.Utc);

        Assert.Equal(timestamp, new PageRequest(timestamp: timestamp).Timestamp);
    }

    [Fact]
    public void ReadsAnUnspecifiedTimestampAsUtc()
    {
        DateTime timestamp = new(2026, 3, 1, 12, 0, 0, DateTimeKind.Unspecified);

        PageRequest request = new(timestamp: timestamp);

        Assert.Equal(DateTimeKind.Utc, request.Timestamp.Kind);
        Assert.Equal(timestamp.Ticks, request.Timestamp.Ticks);
    }

    [Fact]
    public void ConvertsALocalTimestampToUtc()
    {
        DateTime timestamp = new(2026, 3, 1, 12, 0, 0, DateTimeKind.Local);

        PageRequest request = new(timestamp: timestamp);

        Assert.Equal(DateTimeKind.Utc, request.Timestamp.Kind);
        Assert.Equal(timestamp.ToUniversalTime(), request.Timestamp);
    }
}
