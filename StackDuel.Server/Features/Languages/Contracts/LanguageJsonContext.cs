using System.Text.Json.Serialization;

namespace StackDuel.Server.Features.Languages.Contracts;

[JsonSerializable(typeof(IReadOnlyList<Language>))]
[JsonSerializable(typeof(IReadOnlyList<LanguageDetail>))]
internal sealed partial class LanguageJsonContext : JsonSerializerContext;
