using System.Text.Json;
using StackDuel.Server.Features.Problems.Domain.Enums;

namespace StackDuel.Server.Features.Execution.Programs;

internal static class OutputComparer
{
    private const double Tolerance = 1e-6;

    public static bool Matches(TestType testType, string expectedJson, string? actual)
    {
        if (actual is null)
            return false;

        JsonElement expected = JsonElement.Parse(expectedJson);

        if (testType == TestType.Stdio)
            return Lines(expected.GetString()!).SequenceEqual(Lines(actual));

        try
        {
            return Matches(expected, JsonElement.Parse(actual));
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException)
        {
            return false;
        }
    }

    private static bool Matches(JsonElement expected, JsonElement actual)
    {
        if (expected.ValueKind != actual.ValueKind)
            return false;

        return expected.ValueKind switch
        {
            JsonValueKind.Number => NumbersMatch(expected, actual),
            JsonValueKind.String => expected.GetString() == actual.GetString(),
            JsonValueKind.Array => expected.GetArrayLength() == actual.GetArrayLength()
                && expected.EnumerateArray().Zip(actual.EnumerateArray()).All(pair => Matches(pair.First, pair.Second)),
            JsonValueKind.Object => expected.GetPropertyCount() == actual.GetPropertyCount()
                && expected
                    .EnumerateObject()
                    .All(property =>
                        actual.TryGetProperty(property.Name, out JsonElement value) && Matches(property.Value, value)
                    ),
            _ => true,
        };
    }

    private static bool NumbersMatch(JsonElement expected, JsonElement actual)
    {
        if (expected.TryGetInt64(out long expectedInteger) && actual.TryGetInt64(out long actualInteger))
            return expectedInteger == actualInteger;

        double wanted = expected.GetDouble();

        return Math.Abs(wanted - actual.GetDouble()) <= Tolerance * Math.Max(1, Math.Abs(wanted));
    }

    private static IEnumerable<string> Lines(string text) => text.TrimEnd().Split('\n').Select(line => line.TrimEnd());
}
