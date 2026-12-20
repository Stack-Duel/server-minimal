using StackDuel.Kernel.Domain;

namespace StackDuel.Kernel.Tests;

public class EntityTests
{
    [Fact]
    public void NewEntity_GetsANonEmptyId()
    {
        TestEntity entity = new();

        Assert.NotEqual(Guid.Empty, entity.Id);
    }

    [Fact]
    public void NewEntities_GetDistinctIds()
    {
        TestEntity first = new();
        TestEntity second = new();

        Assert.NotEqual(first.Id, second.Id);
    }

    [Fact]
    public void Equals_IsTrueForTheSameIdAndType()
    {
        Guid id = Guid.NewGuid();

        Assert.Equal(new TestEntity(id), new TestEntity(id));
    }

    [Fact]
    public void Equals_IsFalseForDifferentIds()
    {
        Assert.NotEqual(new TestEntity(Guid.NewGuid()), new TestEntity(Guid.NewGuid()));
    }

    [Fact]
    public void Equals_IsFalseAcrossTypesSharingAnId()
    {
        Guid id = Guid.NewGuid();

        Entity entity = new TestEntity(id);
        Entity other = new OtherTestEntity(id);

        Assert.NotEqual(entity, other);
    }

    [Fact]
    public void Equals_IsFalseForNull()
    {
        TestEntity entity = new();

        Assert.False(entity.Equals(null));
    }

    [Fact]
    public void GetHashCode_MatchesForTheSameId()
    {
        Guid id = Guid.NewGuid();

        Assert.Equal(new TestEntity(id).GetHashCode(), new TestEntity(id).GetHashCode());
    }

    [Fact]
    public void EqualityOperator_HandlesNullOnEitherSide()
    {
        TestEntity entity = new();

        Assert.True((TestEntity?)null == (TestEntity?)null);
        Assert.False(entity == null);
        Assert.False(null == entity);
    }

    [Fact]
    public void InequalityOperator_IsTheInverseOfEquality()
    {
        Guid id = Guid.NewGuid();

        TestEntity left = new(id);
        TestEntity right = new(id);

        Assert.False(left != right);
        Assert.True(left != new TestEntity());
    }
}
