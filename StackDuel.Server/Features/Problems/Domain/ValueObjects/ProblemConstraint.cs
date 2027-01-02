using System.Globalization;

namespace StackDuel.Server.Features.Problems.Domain.ValueObjects;

public sealed record ProblemConstraint(
    string Kind,
    string? Subject,
    decimal? Minimum,
    decimal? Maximum,
    string? Characters,
    string? Description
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
        Minimum == Maximum
            ? $"`{subject} == {Number(Minimum!.Value)}`"
            : $"`{Number(Minimum!.Value)} <= {subject} <= {Number(Maximum!.Value)}`";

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
