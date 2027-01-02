using StackDuel.Server.Features.Problems.Contracts;
using StackDuel.Server.Features.Problems.Domain.Enums;
using StackDuel.Server.Features.Problems.Domain.ValueObjects;

namespace StackDuel.Server.Features.Problems.Generation;

internal sealed record InputSpecification(
    TestType TestType,
    IReadOnlyList<TypedName> Parameters,
    IReadOnlyList<MethodSignature> Methods,
    IReadOnlyList<CustomType> Types,
    IReadOnlyList<ProblemConstraint> Constraints,
    string? TextTemplate = null
);

internal sealed class InputGenerationException(string message) : Exception(message);
