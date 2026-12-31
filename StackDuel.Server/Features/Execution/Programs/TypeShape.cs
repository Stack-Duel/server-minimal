using StackDuel.Server.Features.Problems.Contracts;
using StackDuel.Server.Features.Problems.Domain.Enums;
using StackDuel.Server.Features.Problems.ProvidedCode;

namespace StackDuel.Server.Features.Execution.Programs;

internal sealed record ShapeField(string Name, TypeExpression Type, bool IsLink);

internal sealed record TypeShape(string Name, ValueEncoding Encoding, IReadOnlyList<ShapeField> Fields)
{
    public ShapeField Value => Fields.Single(item => !item.IsLink);

    public IReadOnlyList<ShapeField> Links => [.. Fields.Where(item => item.IsLink)];

    public static TypeShape From(CustomType type)
    {
        TypeShape shape = new(
            type.Name,
            type.Encoding,
            [
                .. type.Fields.Select(field => new ShapeField(
                    field.Name,
                    TypeExpression.Parse(field.Type),
                    field.Type.TrimEnd('?') == type.Name
                )),
            ]
        );

        int? links = type.Encoding switch
        {
            ValueEncoding.Properties => null,
            ValueEncoding.LinkedList => 1,
            ValueEncoding.BinaryTree => 2,
            _ => throw new UnsupportedProgramException(
                $"{type.Name} uses the {type.Encoding} encoding, which cannot be run yet."
            ),
        };

        if (links is not null && (shape.Links.Count != links || shape.Fields.Count != links + 1))
        {
            throw new UnsupportedProgramException(
                $"{type.Name} needs one value and {links} references to itself to be a {type.Encoding}."
            );
        }

        return shape;
    }
}
