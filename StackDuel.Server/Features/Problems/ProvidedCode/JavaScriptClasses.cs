namespace StackDuel.Server.Features.Problems.ProvidedCode;

internal static class JavaScriptClasses
{
    public static string Write(IReadOnlyList<ProvidedClass> classes) => string.Join("\n", classes.Select(Write));

    private static string Write(ProvidedClass type)
    {
        var parameters = type.Fields.Select(field => field.HasDefault ? $"{field.Name} = null" : field.Name);
        var assignments = type.Fields.Select(field => $"    this.{field.Name} = {field.Name};\n");

        var methods = type.Methods.Select(method =>
            $"\n  {method.Name}({string.Join(", ", method.Parameters.Select(parameter => parameter.Name))}) {{ ... }}\n"
        );

        return $"class {type.Name} {{\n  constructor({string.Join(", ", parameters)}) {{\n{string.Concat(assignments)}  }}\n{string.Concat(methods)}}}\n";
    }
}
