using StackDuel.Kernel.Domain;

namespace StackDuel.Server.Features.Problems.Domain.Exceptions;

public sealed class InvalidDifficultyException(string reason) : DomainException($"Difficulty is invalid: {reason}") { }
