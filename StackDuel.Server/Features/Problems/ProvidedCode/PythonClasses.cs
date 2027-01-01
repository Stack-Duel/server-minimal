using System.Text.RegularExpressions;

namespace StackDuel.Server.Features.Problems.ProvidedCode;

internal static partial class PythonClasses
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

        string body = type.Fields.Count == 0 ? "        pass\n" : string.Concat(assignments);

        return $"class {type.Name}:\n    def __init__(self{string.Concat(parameters)}):\n{body}{string.Concat(type.Methods.Select(Write))}";
    }

    private static string Write(ProvidedMethod method)
    {
        var parameters = method.Parameters.Select(parameter =>
            $", {SnakeCase(parameter.Name)}: {Annotation(parameter.Type)}"
        );

        return $"\n    def {SnakeCase(method.Name)}(self{string.Concat(parameters)}) -> {Annotation(method.ReturnType)}: ...\n";
    }

    private static string SnakeCase(string name) => WordStart().Replace(name, "_").ToLowerInvariant();

    [GeneratedRegex("(?<=[a-z0-9])(?=[A-Z])|(?<=[A-Z])(?=[A-Z][a-z])")]
    private static partial Regex WordStart();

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
