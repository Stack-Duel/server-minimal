using StackDuel.Kernel.Domain;

namespace StackDuel.Server.Features.Problems.Domain.Exceptions;

public sealed class InvalidTitleException(string reason) : DomainException($"Title is invalid: {reason}") { }
