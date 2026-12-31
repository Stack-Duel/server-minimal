namespace StackDuel.Server.Features.Problems.ProvidedCode;

internal abstract record TypeExpression
{
    public static TypeExpression Parse(string type)
    {
        if (type.EndsWith("[]", StringComparison.Ordinal))
            return new ListOf(Parse(type[..^2]));

        if (type.EndsWith('?'))
            return new Nullable(Parse(type[..^1]));

        return type switch
        {
            "integer" or "decimal" or "boolean" or "string" or "void" => new Primitive(type),
            _ => new Custom(type),
        };
    }

    public bool ContainsCustomType =>
        this switch
        {
            ListOf list => list.Item.ContainsCustomType,
            Nullable nullable => nullable.Value.ContainsCustomType,
            Custom => true,
            _ => false,
        };

    public sealed record Primitive(string Name) : TypeExpression;

    public sealed record Custom(string Name) : TypeExpression;

    public sealed record ListOf(TypeExpression Item) : TypeExpression;

    public sealed record Nullable(TypeExpression Value) : TypeExpression;
}
