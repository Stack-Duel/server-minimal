namespace StackDuel.Server.Features.Problems.Generation;

internal static class CharacterSets
{
    private const string Lowercase = "abcdefghijklmnopqrstuvwxyz";
    private const string Letters = $"{Lowercase}ABCDEFGHIJKLMNOPQRSTUVWXYZ";
    private const string Digits = "0123456789";

    public static string Find(string name) =>
        name switch
        {
            "lowercase_letters" => Lowercase,
            "letters" => Letters,
            "digits" => Digits,
            "letters_and_digits" => $"{Letters}{Digits}",
            "letters_and_spaces" => $"{Letters} ",
            _ => throw new InputGenerationException($"'{name}' is not a set of characters."),
        };
}
