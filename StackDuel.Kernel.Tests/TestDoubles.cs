using StackDuel.Kernel.Domain;

namespace StackDuel.Kernel.Tests;

internal sealed class TestEntity : Entity
{
    public TestEntity() { }

    public TestEntity(Guid id) => Id = id;
}

internal sealed class OtherTestEntity : Entity
{
    public OtherTestEntity(Guid id) => Id = id;
}

internal sealed record TestDomainEvent(string Name) : IDomainEvent;

internal sealed class TestAggregate : AggregateRoot
{
    public void Raise(string name) => AddDomainEvent(new TestDomainEvent(name));
}
