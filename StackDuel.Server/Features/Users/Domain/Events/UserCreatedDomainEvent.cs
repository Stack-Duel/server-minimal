using StackDuel.Kernel.Domain;

namespace StackDuel.Server.Features.Users.Domain.Events;

public sealed record UserCreatedDomainEvent(Guid UserId) : IDomainEvent;
