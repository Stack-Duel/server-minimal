using StackDuel.Kernel.Domain;

namespace StackDuel.Server.Features.Users.Domain.Exceptions;

public sealed class UsernameCooldownException(DateTime lastChangedAt)
    : DomainException($"Username can only be changed once every 30 days. Last changed at: {lastChangedAt}.") { }
