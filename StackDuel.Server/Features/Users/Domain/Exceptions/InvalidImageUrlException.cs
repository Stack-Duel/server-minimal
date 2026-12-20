using StackDuel.Kernel.Domain;

namespace StackDuel.Server.Features.Users.Domain.Exceptions;

public sealed class InvalidImageUrlException(string reason) : DomainException($"Image URL is invalid: {reason}") { }
