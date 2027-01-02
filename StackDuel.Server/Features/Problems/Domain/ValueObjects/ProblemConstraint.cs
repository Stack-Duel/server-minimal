using System.Globalization;
using System.Text.Json.Nodes;

namespace StackDuel.Server.Features.Problems.Domain.ValueObjects;

public sealed record ProblemConstraint(
    string Kind,
    string? Subject,
    decimal? Minimum,
    decimal? Maximum,
    string? Characters,
    string? Description,
    string? MinimumSubject = null,
    string? MaximumSubject = null,
    string? Direction = null,
    string? Choices = null
)
{
    private const int SmallestWrittenPower = 4;

    public string Text =>
        Kind switch
        {
            "value" => Range(Subject!),
            "length" => Range($"{Subject}.length"),
            "characters" => $"`{Subject}` contains only {CharactersText}.",
            "nodes" => $"`{Subject}` has {Count("node")}.",
            "depth" => $"`{Subject}` is nested at most {Plural(Maximum!.Value, "level")} deep.",
            "calls" => $"The tests make {Count("call")}.",
            "rule" => Description!,
            "order" => $"`{Subject}` is sorted in {Direction} order.",
            "unique" => $"All values in `{Subject}` are unique.",
            "choices" => $"`{Subject}` is {ChoicesText}.",
            "search_tree" => $"`{Subject}` is a valid binary search tree.",
            "same_lengths" => $"Every row of `{Subject}` has the same length.",
            _ => throw new InvalidOperationException($"'{Kind}' is not a kind of constraint."),
        };

    private string CharactersText =>
        Characters switch
        {
            "lowercase_letters" => "lowercase English letters",
            "letters" => "English letters",
            "digits" => "digits",
            "letters_and_digits" => "English letters and digits",
            "letters_and_spaces" => "English letters and spaces",
            _ => throw new InvalidOperationException($"'{Characters}' is not a set of characters."),
        };

    private string Range(string subject) =>
        LowerText == UpperText ? $"`{subject} == {LowerText}`" : $"`{LowerText} <= {subject} <= {UpperText}`";

    private string LowerText => MinimumSubject ?? Number(Minimum!.Value);

    private string UpperText => MaximumSubject ?? Number(Maximum!.Value);

    private string ChoicesText
    {
        get
        {
            string[] choices = [.. JsonNode.Parse(Choices!)!.AsArray().Select(choice => $"`{choice}`")];

            return choices.Length == 1 ? choices[0] : $"{string.Join(", ", choices[..^1])} or {choices[^1]}";
        }
    }

    private string Count(string noun) =>
        Minimum == Maximum
            ? $"exactly {Plural(Minimum!.Value, noun)}"
            : $"between {Number(Minimum!.Value)} and {Plural(Maximum!.Value, noun)}";

    private static string Plural(decimal count, string noun) => $"{Number(count)} {noun}{(count == 1 ? "" : "s")}";

    private static string Number(decimal value)
    {
        if (value == int.MaxValue)
            return "2^31 - 1";

        if (value == int.MinValue)
            return "-2^31";

        string digits = value.ToString("0.############################", CultureInfo.InvariantCulture);
        string unsigned = digits.TrimStart('-');
        bool isPower = unsigned[0] == '1' && unsigned.Length > SmallestWrittenPower && unsigned[1..].All(d => d == '0');

        return isPower ? $"{(value < 0 ? "-" : "")}10^{unsigned.Length - 1}" : digits;
    }
}
