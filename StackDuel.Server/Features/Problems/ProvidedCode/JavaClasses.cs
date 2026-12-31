namespace StackDuel.Server.Features.Problems.ProvidedCode;

internal static class JavaClasses
{
    public static string Write(IReadOnlyList<ProvidedClass> classes) => string.Join("\n", classes.Select(Write));

    private static string Write(ProvidedClass type)
    {
        var fields = type.Fields.Select(field => $"    {NameOf(field.Type)} {field.Name};\n");
        var parameters = type.Fields.Select(field => $"{NameOf(field.Type)} {field.Name}");
        var assignments = type.Fields.Select(field => $"        this.{field.Name} = {field.Name};\n");

        var methods = type.Methods.Select(method =>
            $"\n    {NameOf(method.ReturnType)} {method.Name}({string.Join(", ", method.Parameters.Select(parameter => $"{NameOf(parameter.Type)} {parameter.Name}"))});\n"
        );

        return $"class {type.Name} {{\n{string.Concat(fields)}\n    {type.Name}({string.Join(", ", parameters)}) {{\n{string.Concat(assignments)}    }}\n{string.Concat(methods)}}}\n";
    }

    private static string NameOf(TypeExpression type) =>
        type switch
        {
            TypeExpression.Primitive { Name: "integer" } => "int",
            TypeExpression.Primitive { Name: "decimal" } => "double",
            TypeExpression.Primitive { Name: "boolean" } => "boolean",
            TypeExpression.Primitive { Name: "void" } => "void",
            TypeExpression.Primitive => "String",
            TypeExpression.ListOf list => $"{NameOf(list.Item)}[]",
            TypeExpression.Nullable { Value: TypeExpression.Primitive { Name: "integer" } } => "Integer",
            TypeExpression.Nullable { Value: TypeExpression.Primitive { Name: "decimal" } } => "Double",
            TypeExpression.Nullable { Value: TypeExpression.Primitive { Name: "boolean" } } => "Boolean",
            TypeExpression.Nullable nullable => NameOf(nullable.Value),
            TypeExpression.Custom custom => custom.Name,
            _ => throw new ArgumentOutOfRangeException(nameof(type)),
        };
}
