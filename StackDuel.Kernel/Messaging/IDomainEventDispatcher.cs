using StackDuel.Kernel.Domain;

namespace StackDuel.Kernel.Messaging;

public interface IDomainEventDispatcher
{
    ValueTask DispatchAsync(IEnumerable<IDomainEvent> domainEvents, CancellationToken cancellationToken);
}
