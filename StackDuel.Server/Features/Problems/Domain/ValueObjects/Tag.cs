using System.Text.RegularExpressions;
using StackDuel.Server.Features.Problems.Domain.Exceptions;

namespace StackDuel.Server.Features.Problems.Domain.ValueObjects;

public sealed partial record Tag
{
    public Tag(string value)
    {
        string normalized = Normalize(value);

        if (normalized.Length < MinLength || normalized.Length > MaxLength)
            throw new InvalidTagException($"Tag must be between {MinLength} and {MaxLength} characters.");

        if (!HashtagPattern().IsMatch(normalized))
            throw new InvalidTagException(
                "Tag must be lowercase letters and digits, separated by single hyphens or underscores."
            );

        Value = normalized;
    }

    public static implicit operator string(Tag tag) => tag.Value;

    public override string ToString() => Value;

    public static readonly int MinLength = 1;

    public static readonly int MaxLength = 50;

    public string Value { get; }

    private static string Normalize(string value) =>
        string.IsNullOrWhiteSpace(value)
            ? throw new InvalidTagException("Tag cannot be null or whitespace.")
            : value.Trim().ToLowerInvariant();

    [GeneratedRegex(@"^[a-z0-9]+([-_][a-z0-9]+)*$")]
    private static partial Regex HashtagPattern();
}
