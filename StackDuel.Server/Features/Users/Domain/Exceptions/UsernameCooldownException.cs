using StackDuel.Kernel.Domain;

namespace StackDuel.Server.Features.Users.Domain.Exceptions;

public sealed class UsernameCooldownException(DateTime lastChangedAt, DateTime availableAt)
    : DomainException($"Username was last changed at {lastChangedAt:O} and can be changed again at {availableAt:O}.")
{
    public DateTime LastChangedAt { get; } = lastChangedAt;

    public DateTime AvailableAt { get; } = availableAt;
}
