using StackDuel.Kernel.Domain;

namespace StackDuel.Server.Features.Problems.Domain.Exceptions;

public sealed class InvalidTagException(string reason) : DomainException($"Tag is invalid: {reason}") { }
