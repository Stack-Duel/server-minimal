using StackDuel.Kernel.Domain;
using StackDuel.Kernel.Messaging;

namespace StackDuel.Server.Messaging;

public sealed class DomainEventDispatcher(Mediator.IPublisher publisher) : IDomainEventDispatcher
{
    public async ValueTask DispatchAsync(IEnumerable<IDomainEvent> domainEvents, CancellationToken cancellationToken)
    {
        foreach (var domainEvent in domainEvents)
            await publisher.Publish((object)domainEvent, cancellationToken);
    }
}
