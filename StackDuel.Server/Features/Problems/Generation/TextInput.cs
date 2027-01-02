using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace StackDuel.Server.Features.Problems.Generation;

internal static partial class TextInput
{
    private const string LengthSuffix = ".length";

    public static JsonNode Write(string template, IReadOnlyDictionary<string, JsonNode?> values) =>
        JsonValue.Create(Placeholder().Replace(template, match => Value(match.Groups[1].Value, values)));

    private static string Value(string name, IReadOnlyDictionary<string, JsonNode?> values)
    {
        bool isLength = name.EndsWith(LengthSuffix, StringComparison.Ordinal);
        string parameter = isLength ? name[..^LengthSuffix.Length] : name;

        if (!values.TryGetValue(parameter, out JsonNode? value))
            throw new InputGenerationException($"The text template uses '{parameter}', which is not an input.");

        if (!isLength)
            return Text(value);

        return value switch
        {
            JsonArray items => $"{items.Count}",
            not null when value.GetValueKind() == JsonValueKind.String => $"{value.GetValue<string>().Length}",
            _ => throw new InputGenerationException($"'{parameter}' has no length to write."),
        };
    }

    private static string Text(JsonNode? value) =>
        value switch
        {
            JsonArray items when items.Any(item => item is JsonArray) => string.Join('\n', items.Select(Text)),
            JsonArray items => string.Join(' ', items.Select(Text)),
            JsonObject or null => throw new InputGenerationException("Only plain values and lists can be text."),
            _ => value.GetValueKind() == JsonValueKind.String ? value.GetValue<string>() : value.ToJsonString(),
        };

    [GeneratedRegex(@"\{([A-Za-z_][A-Za-z0-9_]*(?:\.length)?)\}")]
    private static partial Regex Placeholder();
}
