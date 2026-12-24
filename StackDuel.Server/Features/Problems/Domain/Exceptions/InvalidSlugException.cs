using StackDuel.Kernel.Domain;

namespace StackDuel.Server.Features.Problems.Domain.Exceptions;

public sealed class InvalidSlugException(string reason) : DomainException($"Slug is invalid: {reason}") { }
