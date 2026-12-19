namespace StackDuel.Kernel.Domain;

public interface IAggregateFactory<TAggregate, TParams>
    where TAggregate : AggregateRoot
{
    TAggregate Create(TParams parameters);
}
