using StackDuel.Kernel.Domain;

namespace StackDuel.Server.Features.Users.Domain.Exceptions;

public sealed class InvalidUsernameException(string reason) : DomainException($"Username is invalid: {reason}") { }
