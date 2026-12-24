using StackDuel.Server.Features.Problems.Domain.Exceptions;

namespace StackDuel.Server.Features.Problems.Domain.ValueObjects;

public sealed record Title
{
    public Title(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new InvalidTitleException("Title cannot be null or whitespace.");

        string trimmed = CollapseWhitespace(value);

        if (trimmed.Length < MinLength || trimmed.Length > MaxLength)
            throw new InvalidTitleException($"Title must be between {MinLength} and {MaxLength} characters.");

        Value = trimmed;
    }

    public static implicit operator string(Title title) => title.Value;

    public override string ToString() => Value;

    public static readonly int MinLength = 3;

    public static readonly int MaxLength = 200;

    public string Value { get; }

    private static string CollapseWhitespace(string value) =>
        string.Join(' ', value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
}
