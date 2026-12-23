using StackDuel.Kernel.Domain;

namespace StackDuel.Server.Features.Users.Domain.Events;

public sealed record UserAccessContextChangedDomainEvent(string Sub) : IDomainEvent;
