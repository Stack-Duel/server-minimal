using StackDuel.Kernel.Domain;

namespace StackDuel.Server.Features.Users.Domain.Exceptions;

public sealed class InvalidUserSubException : DomainException
{
    public InvalidUserSubException()
        : base("User sub is required.") { }
}
