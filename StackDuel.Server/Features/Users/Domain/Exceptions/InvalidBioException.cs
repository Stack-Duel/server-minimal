using StackDuel.Kernel.Domain;

namespace StackDuel.Server.Features.Users.Domain.Exceptions;

public sealed class InvalidBioException(string reason) : DomainException($"Bio is invalid: {reason}") { }
