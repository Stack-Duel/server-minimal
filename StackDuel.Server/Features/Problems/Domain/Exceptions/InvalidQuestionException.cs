using StackDuel.Kernel.Domain;

namespace StackDuel.Server.Features.Problems.Domain.Exceptions;

public sealed class InvalidQuestionException(string reason) : DomainException($"Question is invalid: {reason}") { }
