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

    public virtual bool ContainsCustomType => false;

    public sealed record Primitive(string Name) : TypeExpression;

    public sealed record Custom(string Name) : TypeExpression
    {
        public override bool ContainsCustomType => true;
    }

    public sealed record ListOf(TypeExpression Item) : TypeExpression
    {
        public override bool ContainsCustomType => Item.ContainsCustomType;
    }

    public sealed record Nullable(TypeExpression Value) : TypeExpression
    {
        public override bool ContainsCustomType => Value.ContainsCustomType;
    }
}
