namespace StackDuel.Server.Features.Problems.ProvidedCode;

internal static class CppClasses
{
    public static string Write(IReadOnlyList<ProvidedClass> classes)
    {
        string declarations =
            classes.Count == 1 ? "" : string.Concat(classes.Select(type => $"struct {type.Name};\n")) + "\n";

        return declarations + string.Join("\n", classes.Select(Write));
    }

    private static string Write(ProvidedClass type)
    {
        var fields = type.Fields.Select(field => $"    {NameOf(field.Type)} {field.Name};\n");
        var parameters = type.Fields.Select(field =>
            $"{NameOf(field.Type)} {field.Name}{(field.HasDefault ? " = {}" : "")}"
        );
        var initializers = type.Fields.Select(field => $"{field.Name}({field.Name})");

        string initializerList = type.Fields.Count == 0 ? " " : $"\n        : {string.Join(", ", initializers)} ";

        var methods = type.Methods.Select(method =>
            $"\n    {NameOf(method.ReturnType)} {method.Name}({string.Join(", ", method.Parameters.Select(parameter => $"{NameOf(parameter.Type)} {parameter.Name}"))});\n"
        );

        return $"struct {type.Name} {{\n{string.Concat(fields)}\n    {type.Name}({string.Join(", ", parameters)}){initializerList}{{}}\n{string.Concat(methods)}}};\n";
    }

    private static string NameOf(TypeExpression type) =>
        type switch
        {
            TypeExpression.Primitive { Name: "integer" } => "int",
            TypeExpression.Primitive { Name: "decimal" } => "double",
            TypeExpression.Primitive { Name: "boolean" } => "bool",
            TypeExpression.Primitive { Name: "void" } => "void",
            TypeExpression.Primitive => "std::string",
            TypeExpression.ListOf list => $"std::vector<{NameOf(list.Item)}>",
            TypeExpression.Nullable { Value: TypeExpression.Custom custom } => $"{custom.Name}*",
            TypeExpression.Nullable nullable => $"std::optional<{NameOf(nullable.Value)}>",
            TypeExpression.Custom custom => $"{custom.Name}*",
            _ => throw new ArgumentOutOfRangeException(nameof(type)),
        };
}
