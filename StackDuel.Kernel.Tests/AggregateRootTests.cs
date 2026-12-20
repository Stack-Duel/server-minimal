using StackDuel.Kernel.Domain;

namespace StackDuel.Kernel.Tests;

public class AggregateRootTests
{
    [Fact]
    public void NewAggregate_HasNoDomainEvents()
    {
        TestAggregate aggregate = new();

        Assert.Empty(aggregate.DomainEvents);
    }

    [Fact]
    public void AddDomainEvent_RecordsTheEventInOrder()
    {
        TestAggregate aggregate = new();

        aggregate.Raise("first");
        aggregate.Raise("second");

        Assert.Equal(["first", "second"], aggregate.DomainEvents.Cast<TestDomainEvent>().Select(e => e.Name));
    }

    [Fact]
    public void PopDomainEvents_ReturnsTheEventsAndClearsThem()
    {
        TestAggregate aggregate = new();
        aggregate.Raise("only");

        IReadOnlyList<IDomainEvent> popped = aggregate.PopDomainEvents();

        Assert.Single(popped);
        Assert.Empty(aggregate.DomainEvents);
    }

    [Fact]
    public void PopDomainEvents_ReturnsASnapshotUnaffectedByLaterChanges()
    {
        TestAggregate aggregate = new();
        aggregate.Raise("first");

        IReadOnlyList<IDomainEvent> popped = aggregate.PopDomainEvents();
        aggregate.Raise("second");

        Assert.Single(popped);
    }

    [Fact]
    public void PopDomainEvents_IsEmptyWhenNothingWasRaised()
    {
        TestAggregate aggregate = new();

        Assert.Empty(aggregate.PopDomainEvents());
    }
}
