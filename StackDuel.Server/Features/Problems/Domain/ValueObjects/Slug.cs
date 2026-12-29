using System.Text;
using System.Text.RegularExpressions;
using StackDuel.Server.Features.Problems.Domain.Exceptions;

namespace StackDuel.Server.Features.Problems.Domain.ValueObjects;

public sealed partial record Slug
{
    public Slug(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new InvalidSlugException("Slug cannot be null or whitespace.");

        string trimmed = value.Trim();

        if (trimmed.Length < MinLength || trimmed.Length > MaxLength)
            throw new InvalidSlugException($"Slug must be between {MinLength} and {MaxLength} characters.");

        if (!SlugPattern().IsMatch(trimmed))
            throw new InvalidSlugException("Slug must be lowercase letters and digits, separated by single hyphens.");

        Value = trimmed;
    }

    public static Slug FromTitle(Title title)
    {
        ArgumentNullException.ThrowIfNull(title);

        StringBuilder builder = new(title.Value.Length);

        foreach (char character in title.Value)
        {
            if (char.IsAsciiLetterOrDigit(character))
                builder.Append(char.ToLowerInvariant(character));
            else if (!Apostrophes.Contains(character) && builder.Length > 0 && builder[^1] != Separator)
                builder.Append(Separator);
        }

        string slug = builder.ToString().Trim(Separator);

        return slug.Length == 0
            ? throw new InvalidSlugException($"'{title.Value}' has no letters or digits to build a slug from.")
            : new Slug(slug.Length > MaxLength ? slug[..MaxLength].Trim(Separator) : slug);
    }

    public static implicit operator string(Slug slug) => slug.Value;

    public override string ToString() => Value;

    public static readonly int MinLength = 1;

    public static readonly int MaxLength = 200;

    public string Value { get; }

    private const char Separator = '-';

    private const string Apostrophes = "'\u2018\u2019";

    [GeneratedRegex(@"^[a-z0-9]+(-[a-z0-9]+)*$")]
    private static partial Regex SlugPattern();
}
