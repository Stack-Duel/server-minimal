using System.Text.Json;
using System.Text.Json.Serialization;
using StackDuel.Server.Features.Problems.Contracts;

namespace StackDuel.Server.Features.Problems.Persistence;

internal sealed record StoredCodeSignature(
    IReadOnlyList<TypedName> Parameters,
    string? ReturnType,
    IReadOnlyList<MethodSignature>? Methods
);

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(StoredCodeSignature))]
[JsonSerializable(typeof(IReadOnlyList<TypedName>))]
[JsonSerializable(typeof(IReadOnlyList<MethodSignature>))]
internal sealed partial class SignatureJsonContext : JsonSerializerContext;
