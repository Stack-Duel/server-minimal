using StackDuel.Server.Features.Problems.Contracts;

namespace StackDuel.Server.Features.Problems.ProvidedCode;

internal sealed record ProvidedField(string Name, TypeExpression Type, bool HasDefault);

internal sealed record ProvidedParameter(string Name, TypeExpression Type);

internal sealed record ProvidedMethod(
    string Name,
    IReadOnlyList<ProvidedParameter> Parameters,
    TypeExpression ReturnType
);

internal sealed record ProvidedClass(
    string Name,
    IReadOnlyList<ProvidedField> Fields,
    IReadOnlyList<ProvidedMethod> Methods
);

internal static class ProvidedCodeWriter
{
    public static string? Write(string language, IReadOnlyList<CustomType> types)
    {
        if (types.Count == 0)
            return null;

        ProvidedClass[] classes = [.. types.Select(ToClass)];

        return language switch
        {
            "javascript" => JavaScriptClasses.Write(classes),
            "python" => PythonClasses.Write(classes),
            "java" => JavaClasses.Write(classes),
            "cpp" => CppClasses.Write(classes),
            _ => null,
        };
    }

    private static ProvidedClass ToClass(CustomType type)
    {
        TypeExpression[] expressions = [.. type.Fields.Select(field => TypeExpression.Parse(field.Type))];
        int lastRequired = Array.FindLastIndex(expressions, expression => expression is not TypeExpression.Nullable);

        return new ProvidedClass(
            type.Name,
            [
                .. type.Fields.Select(
                    (field, index) => new ProvidedField(field.Name, expressions[index], index > lastRequired)
                ),
            ],
            [.. type.Methods.Select(ToMethod)]
        );
    }

    private static ProvidedMethod ToMethod(MethodSignature method) =>
        new(
            method.Name,
            [
                .. method.Parameters.Select(parameter => new ProvidedParameter(
                    parameter.Name,
                    TypeExpression.Parse(parameter.Type)
                )),
            ],
            TypeExpression.Parse(method.ReturnType)
        );
}
