namespace StackDuel.Server.Features.Problems.ProvidedCode;

internal static class PythonClasses
{
    public static string Write(IReadOnlyList<ProvidedClass> classes) => string.Join("\n\n", classes.Select(Write));

    private static string Write(ProvidedClass type)
    {
        var parameters = type.Fields.Select(field =>
            $", {SnakeCase(field.Name)}: {Annotation(field.Type)}{(field.HasDefault ? " = None" : "")}"
        );
        var assignments = type.Fields.Select(field =>
            $"        self.{SnakeCase(field.Name)} = {SnakeCase(field.Name)}\n"
        );

        return $"class {type.Name}:\n    def __init__(self{string.Concat(parameters)}):\n{string.Concat(assignments)}{string.Concat(type.Methods.Select(Write))}";
    }

    private static string Write(ProvidedMethod method)
    {
        var parameters = method.Parameters.Select(parameter =>
            $", {SnakeCase(parameter.Name)}: {Annotation(parameter.Type)}"
        );

        return $"\n    def {SnakeCase(method.Name)}(self{string.Concat(parameters)}) -> {Annotation(method.ReturnType)}: ...\n";
    }

    private static string SnakeCase(string name) =>
        string.Concat(
            name.Select(letter => char.IsAsciiLetterUpper(letter) ? $"_{char.ToLowerInvariant(letter)}" : $"{letter}")
        );

    private static string Annotation(TypeExpression type) =>
        type.ContainsCustomType ? $"\"{NameOf(type)}\"" : NameOf(type);

    private static string NameOf(TypeExpression type) =>
        type switch
        {
            TypeExpression.Primitive { Name: "integer" } => "int",
            TypeExpression.Primitive { Name: "decimal" } => "float",
            TypeExpression.Primitive { Name: "boolean" } => "bool",
            TypeExpression.Primitive { Name: "void" } => "None",
            TypeExpression.Primitive => "str",
            TypeExpression.ListOf list => $"list[{NameOf(list.Item)}]",
            TypeExpression.Nullable nullable => $"{NameOf(nullable.Value)} | None",
            TypeExpression.Custom custom => custom.Name,
            _ => throw new ArgumentOutOfRangeException(nameof(type)),
        };
}
