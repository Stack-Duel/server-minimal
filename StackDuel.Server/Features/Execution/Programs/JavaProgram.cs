using System.Globalization;
using System.Text;
using StackDuel.Server.Features.Problems.Contracts;
using StackDuel.Server.Features.Problems.Domain.Enums;
using StackDuel.Server.Features.Problems.ProvidedCode;

namespace StackDuel.Server.Features.Execution.Programs;

internal static class JavaProgram
{
    private const string Imports = "import java.util.*; import java.util.function.*; import java.util.stream.*; ";

    private const string Runtime = """
            static final class Json {
                private final String text;
                private int at;

                private Json(String text) {
                    this.text = text;
                }

                static Object parse(String text) {
                    return new Json(text).value();
                }

                private char peek() {
                    while (Character.isWhitespace(text.charAt(at))) at++;
                    return text.charAt(at);
                }

                private boolean closes(char end) {
                    if (peek() == ',') at++;
                    if (peek() != end) return false;
                    at++;
                    return true;
                }

                private Object value() {
                    char first = peek();
                    if (first == '"') return string();
                    if (first == '[') {
                        at++;
                        java.util.List<Object> items = new java.util.ArrayList<>();
                        while (!closes(']')) items.add(value());
                        return items;
                    }
                    if (first == '{') {
                        at++;
                        java.util.Map<String, Object> fields = new java.util.HashMap<>();
                        while (!closes('}')) {
                            peek();
                            String name = string();
                            peek();
                            at++;
                            fields.put(name, value());
                        }
                        return fields;
                    }
                    int start = at;
                    while (at < text.length() && ",]} \n\r\t".indexOf(text.charAt(at)) < 0) at++;
                    String word = text.substring(start, at);
                    if (word.equals("null")) return null;
                    if (word.equals("true") || word.equals("false")) return word.equals("true");
                    return new java.math.BigDecimal(word);
                }

                private String string() {
                    StringBuilder result = new StringBuilder();
                    at++;
                    while (text.charAt(at) != '"') {
                        char next = text.charAt(at++);
                        if (next != '\\') {
                            result.append(next);
                            continue;
                        }
                        char escape = text.charAt(at++);
                        switch (escape) {
                            case 'n': result.append('\n'); break;
                            case 't': result.append('\t'); break;
                            case 'r': result.append('\r'); break;
                            case 'b': result.append('\b'); break;
                            case 'f': result.append('\f'); break;
                            case 'u':
                                result.append((char) Integer.parseInt(text.substring(at, at + 4), 16));
                                at += 4;
                                break;
                            default: result.append(escape);
                        }
                    }
                    at++;
                    return result.toString();
                }

                static void write(StringBuilder out, String value) {
                    out.append('"');
                    for (int i = 0; i < value.length(); i++) {
                        char next = value.charAt(i);
                        if (next == '"' || next == '\\') out.append('\\').append(next);
                        else if (next < 32 || next > 126) out.append(String.format("\\%c%04x", 'u', (int) next));
                        else out.append(next);
                    }
                    out.append('"');
                }

                static void visit(java.util.Set<Object> seen, Object node) {
                    if (!seen.add(node)) throw new IllegalStateException("The returned value contains a cycle.");
                }

                static java.util.Set<Object> identities() {
                    return java.util.Collections.newSetFromMap(new java.util.IdentityHashMap<>());
                }
            }

        """;

    public static string Write(ProgramSource source, string playerCode, string marker)
    {
        TypedCode code = new(source, WriteReader, WriteWriter);
        string body = source.TestType == TestType.Class ? CallClass(source, code) : CallFunction(source, code);

        return $$"""
            {{Imports}}{{EscapeUnicode(playerCode)}}

            {{EscapeUnicode(source.ProvidedCode)}}

            class Main {
                public static void main(String[] args) throws Throwable {
                    System.setOut(new java.io.PrintStream(new java.io.FileOutputStream(java.io.FileDescriptor.out), true, "UTF-8"));
                    Object input = Json.parse(new String(System.in.readAllBytes(), "UTF-8"));
                    StringBuilder out = new StringBuilder();
            {{body}}
                    System.out.print("\n{{marker}}" + out + "\n");
                    System.out.flush();
                    System.exit(0);
                }

            {{code.Functions}}
            {{Runtime}}
            }

            """;
    }

    private static string CallFunction(ProgramSource source, TypedCode code)
    {
        (string setup, string arguments) = Arguments(source.Parameters, code, "values");

        return $$"""
                    List<?> values = (List<?>) input;
            {{setup}}
            {{Call(source.ReturnType!, $"new Solution().{source.EntryPoint}({arguments})", code)}}
            """;
    }

    private static string CallClass(ProgramSource source, TypedCode code)
    {
        (string setup, string arguments) = Arguments(source.Parameters, code, "initial");
        StringBuilder cases = new();

        foreach (MethodSignature method in source.Methods)
        {
            (string callSetup, string callArguments) = Arguments(method.Parameters, code, "values");
            cases.Append(
                CultureInfo.InvariantCulture,
                $$"""
                            case "{{method.Name}}": {
                {{callSetup}}
                {{Call(method.ReturnType, $"instance.{method.Name}({callArguments})", code)}}
                                break;
                            }

                """
            );
        }

        return $$"""
                    Map<?, ?> plan = (Map<?, ?>) input;
                    List<?> initial = (List<?>) plan.get("arguments");
                    {{source.EntryPoint}} instance;
                    {
            {{setup}}
                        instance = new {{source.EntryPoint}}({{arguments}});
                    }
                    out.append('[');
                    for (Object each : (List<?>) plan.get("calls")) {
                        Map<?, ?> call = (Map<?, ?>) each;
                        List<?> values = (List<?>) call.get("arguments");
                        if (out.length() > 1) out.append(',');
                        switch ((String) call.get("method")) {
            {{cases}}
                            default: throw new IllegalStateException("Unknown method.");
                        }
                    }
                    out.append(']');
            """;
    }

    private static (string Setup, string Arguments) Arguments(
        IReadOnlyList<TypedName> parameters,
        TypedCode code,
        string values
    ) =>
        (
            string.Join(
                "\n",
                parameters.Select(
                    (parameter, index) =>
                        $"        {NameOf(parameter.Type)} argument{index} = {code.Reader(parameter.Type)}({values}.get({index}));"
                )
            ),
            string.Join(", ", parameters.Select((_, index) => $"argument{index}"))
        );

    private static string Call(string returnType, string call, TypedCode code) =>
        returnType == "void"
            ? $"        {call};\n        out.append(\"null\");"
            : $"        {code.Writer(returnType)}(out, {call});";

    private static string WriteReader(TypedCode code, TypeExpression type, int number)
    {
        string name = JavaClasses.NameOf(type);
        string body = type switch
        {
            TypeExpression.Primitive { Name: "integer" } => "return ((Number) value).intValue();",
            TypeExpression.Primitive { Name: "decimal" } => "return ((Number) value).doubleValue();",
            TypeExpression.Primitive { Name: "boolean" } => "return (Boolean) value;",
            TypeExpression.Primitive => "return (String) value;",
            TypeExpression.Nullable nullable =>
                $"if (value == null) return null; return {code.Reader(nullable.Value)}(value);",
            TypeExpression.ListOf list => $$"""
                if (value == null) return null;
                        List<?> items = (List<?>) value;
                        {{name}} result = new {{NewArray(name)}};
                        for (int i = 0; i < result.length; i++) result[i] = {{code.Reader(list.Item)}}(items.get(i));
                        return result;
                """,
            TypeExpression.Custom custom => ReadCustom(code, code.Shape(custom.Name)),
            _ => throw new ArgumentOutOfRangeException(nameof(type)),
        };

        return $"    static {name} read{number}(Object value) {{\n        {body}\n    }}\n";
    }

    private static string ReadCustom(TypedCode code, TypeShape shape)
    {
        if (shape.Encoding == ValueEncoding.Properties)
        {
            var fields = shape.Fields.Select(field => $"{code.Reader(field.Type)}(fields.get(\"{field.Name}\"))");
            return $"if (value == null) return null; Map<?, ?> fields = (Map<?, ?>) value; return new {shape.Name}({string.Join(", ", fields)});";
        }

        string reader = code.Reader(shape.Value.Type);

        if (shape.Encoding == ValueEncoding.LinkedList)
            return $$"""
                List<?> items = value == null ? List.of() : (List<?>) value;
                        {{shape.Name}} head = null;
                        for (int i = items.size() - 1; i >= 0; i--)
                            head = new {{shape.Name}}({{Create(shape, $"{reader}(items.get(i))", "head")}});
                        return head;
                """;

        return $$"""
            List<{{shape.Name}}> nodes = new ArrayList<>();
                    for (Object item : value == null ? List.of() : (List<?>) value)
                        nodes.add(item == null ? null : new {{shape.Name}}({{Create(
                shape,
                $"{reader}(item)",
                "null"
            )}}));
                    int child = 1;
                    for ({{shape.Name}} node : nodes) {
                        if (node == null) continue;
                        if (child < nodes.size()) node.{{shape.Links[0].Name}} = nodes.get(child++);
                        if (child < nodes.size()) node.{{shape.Links[1].Name}} = nodes.get(child++);
                    }
                    return nodes.isEmpty() ? null : nodes.get(0);
            """;
    }

    private static string WriteWriter(TypedCode code, TypeExpression type, int number)
    {
        string name = JavaClasses.NameOf(type);
        string body = type switch
        {
            TypeExpression.Primitive { Name: "decimal" } =>
                "if (Double.isFinite(value)) out.append(value); else out.append(\"null\");",
            TypeExpression.Primitive { Name: "integer" or "boolean" } => "out.append(value);",
            TypeExpression.Primitive => "if (value == null) out.append(\"null\"); else Json.write(out, value);",
            TypeExpression.Nullable nullable =>
                $"if (value == null) out.append(\"null\"); else {code.Writer(nullable.Value)}(out, value);",
            TypeExpression.ListOf list => $$"""
                if (value == null) {
                            out.append("null");
                            return;
                        }
                        out.append('[');
                        for (int i = 0; i < value.length; i++) {
                            if (i > 0) out.append(',');
                            {{code.Writer(list.Item)}}(out, value[i]);
                        }
                        out.append(']');
                """,
            TypeExpression.Custom custom => WriteCustom(code, code.Shape(custom.Name)),
            _ => throw new ArgumentOutOfRangeException(nameof(type)),
        };

        return $"    static void write{number}(StringBuilder out, {name} value) {{\n        {body}\n    }}\n";
    }

    private static string WriteCustom(TypedCode code, TypeShape shape)
    {
        if (shape.Encoding == ValueEncoding.Properties)
        {
            var fields = shape.Fields.Select(
                (field, index) =>
                    $"out.append(\"{(index == 0 ? "" : ",")}\\\"{field.Name}\\\":\"); {code.Writer(field.Type)}(out, value.{field.Name});"
            );
            return $"if (value == null) {{ out.append(\"null\"); return; }} out.append('{{'); {string.Join(" ", fields)} out.append('}}');";
        }

        string writer = code.Writer(shape.Value.Type);

        if (shape.Encoding == ValueEncoding.LinkedList)
            return $$"""
                Set<Object> seen = Json.identities();
                        out.append('[');
                        for ({{shape.Name}} node = value; node != null; node = node.{{shape.Links[0].Name}}) {
                            Json.visit(seen, node);
                            if (node != value) out.append(',');
                            {{writer}}(out, node.{{shape.Value.Name}});
                        }
                        out.append(']');
                """;

        return $$"""
            Set<Object> seen = Json.identities();
                    List<{{shape.Name}}> nodes = new ArrayList<>();
                    nodes.add(value);
                    int last = 0;
                    for (int i = 0; i < nodes.size(); i++) {
                        {{shape.Name}} node = nodes.get(i);
                        if (node == null) continue;
                        Json.visit(seen, node);
                        last = i + 1;
                        nodes.add(node.{{shape.Links[0].Name}});
                        nodes.add(node.{{shape.Links[1].Name}});
                    }
                    out.append('[');
                    for (int i = 0; i < last; i++) {
                        if (i > 0) out.append(',');
                        if (nodes.get(i) == null) out.append("null");
                        else {{writer}}(out, nodes.get(i).{{shape.Value.Name}});
                    }
                    out.append(']');
            """;
    }

    private static string Create(TypeShape shape, string value, string link) =>
        string.Join(", ", shape.Fields.Select(field => field.IsLink ? link : value));

    private static string NewArray(string arrayType)
    {
        int brackets = arrayType.IndexOf("[]", StringComparison.Ordinal);

        return $"{arrayType[..brackets]}[items.size()]{arrayType[(brackets + 2)..]}";
    }

    private static string NameOf(string type) => JavaClasses.NameOf(TypeExpression.Parse(type));

    private static string EscapeUnicode(string code)
    {
        if (System.Text.Ascii.IsValid(code))
            return code;

        StringBuilder escaped = new(code.Length);

        foreach (char letter in code)
        {
            if (char.IsAscii(letter))
                escaped.Append(letter);
            else
                escaped.Append(CultureInfo.InvariantCulture, $"\\u{(int)letter:x4}");
        }

        return escaped.ToString();
    }
}
