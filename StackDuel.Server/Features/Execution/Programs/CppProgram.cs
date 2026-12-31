using System.Globalization;
using System.Text;
using StackDuel.Server.Features.Problems.Contracts;
using StackDuel.Server.Features.Problems.Domain.Enums;
using StackDuel.Server.Features.Problems.ProvidedCode;

namespace StackDuel.Server.Features.Execution.Programs;

internal static class CppProgram
{
    private const string Runtime = """
        namespace stackduel {

        struct Json {
            char kind = 'n';
            std::string text;
            std::vector<Json> items;
            std::vector<std::string> names;

            const Json& get(const std::string& name) const {
                for (std::size_t i = 0; i < names.size(); i++)
                    if (names[i] == name) return items[i];
                static const Json none;
                return none;
            }
        };

        struct Parser {
            const std::string& text;
            std::size_t at = 0;

            char peek() {
                while (at < text.size() && std::isspace(static_cast<unsigned char>(text[at]))) at++;
                return at < text.size() ? text[at] : '\0';
            }

            bool closes(char end) {
                if (peek() == ',') at++;
                if (peek() != end && peek() != '\0') return false;
                at++;
                return true;
            }

            unsigned hex() {
                unsigned code = static_cast<unsigned>(std::stoul(text.substr(at, 4), nullptr, 16));
                at += 4;
                return code;
            }

            std::string string() {
                std::string result;
                at++;
                while (text[at] != '"') {
                    char next = text[at++];
                    if (next != '\\') {
                        result += next;
                        continue;
                    }
                    char escape = text[at++];
                    if (escape == 'n') result += '\n';
                    else if (escape == 't') result += '\t';
                    else if (escape == 'r') result += '\r';
                    else if (escape == 'b') result += '\b';
                    else if (escape == 'f') result += '\f';
                    else if (escape == 'u') append(result, hex());
                    else result += escape;
                }
                at++;
                return result;
            }

            void append(std::string& result, unsigned code) {
                if (code >= 0xD800 && code < 0xDC00) {
                    at += 2;
                    code = 0x10000 + ((code - 0xD800) << 10) + (hex() - 0xDC00);
                }
                if (code < 0x80) {
                    result += static_cast<char>(code);
                    return;
                }
                int extra = code < 0x800 ? 1 : code < 0x10000 ? 2 : 3;
                const unsigned leads[] = {0, 0xC0, 0xE0, 0xF0};
                result += static_cast<char>(leads[extra] | (code >> (6 * extra)));
                while (extra-- > 0) result += static_cast<char>(0x80 | ((code >> (6 * extra)) & 0x3F));
            }

            Json value() {
                Json result;
                char first = peek();
                if (first == '"') {
                    result.kind = 's';
                    result.text = string();
                } else if (first == '[') {
                    result.kind = 'a';
                    at++;
                    while (!closes(']')) result.items.push_back(value());
                } else if (first == '{') {
                    result.kind = 'o';
                    at++;
                    while (!closes('}')) {
                        peek();
                        result.names.push_back(string());
                        peek();
                        at++;
                        result.items.push_back(value());
                    }
                } else {
                    std::size_t start = at;
                    while (at < text.size() && std::string(",]} \n\r\t").find(text[at]) == std::string::npos) at++;
                    result.text = text.substr(start, at - start);
                    result.kind = result.text == "null" ? 'n' : 'v';
                }
                return result;
            }
        };

        inline void write_string(std::string& out, const std::string& value) {
            out += '"';
            for (char next : value) {
                if (next == '"' || next == '\\') {
                    out += '\\';
                    out += next;
                } else if (static_cast<unsigned char>(next) < 32) {
                    char buffer[8];
                    std::snprintf(buffer, sizeof buffer, "\\u%04x", static_cast<unsigned>(next));
                    out += buffer;
                } else {
                    out += next;
                }
            }
            out += '"';
        }

        inline void write_double(std::string& out, double value) {
            if (!std::isfinite(value)) {
                out += "null";
                return;
            }
            char buffer[40];
            std::snprintf(buffer, sizeof buffer, "%.17g", value);
            out += buffer;
        }

        inline void visit(std::set<const void*>& seen, const void* node) {
            if (!seen.insert(node).second) throw std::runtime_error("The returned value contains a cycle.");
        }

        """;

    public static string Write(ProgramSource source, string playerCode, string marker)
    {
        TypedCode code = new(source, WriteReader, WriteWriter);
        string body = source.TestType == TestType.Class ? CallClass(source, code) : CallFunction(source, code);
        string declarations = string.Concat([
            .. code.Readers.Select(reader =>
                $"{CppClasses.NameOf(reader.Type)} read{reader.Number}(const Json& value);\n"
            ),
            .. code.Writers.Select(writer =>
                $"void write{writer.Number}(std::string& out, {CppClasses.NameOf(writer.Type)} const& value);\n"
            ),
        ]);
        string forward = string.Concat(source.Types.Select(type => $"struct {type.Type.Name};\n"));

        return $$"""
            #include <bits/stdc++.h>
            using namespace std;
            {{forward}}{{source.ProvidedCode}}
            #line 1 "solution.cpp"
            {{playerCode}}
            #line 1 "runner.cpp"
            {{Runtime}}
            {{declarations}}
            {{code.Functions}}
            }

            int main() {
                using namespace stackduel;
                std::string text((std::istreambuf_iterator<char>(std::cin)), std::istreambuf_iterator<char>());
                Json input = Parser{text}.value();
                std::string out;
            {{body}}
                std::cout.flush();
                std::fflush(stdout);
                std::string line = "\n{{marker}}" + out + "\n";
                std::fwrite(line.data(), 1, line.size(), stdout);
                std::fflush(stdout);
                std::_Exit(0);
            }

            """;
    }

    private static string CallFunction(ProgramSource source, TypedCode code)
    {
        (string setup, string arguments) = Arguments(source.Parameters, code, "input");

        return $"    ::Solution solution;\n{setup}\n{Call(source.ReturnType!, $"solution.{source.EntryPoint}({arguments})", code)}";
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
                        if (method == "{{method.Name}}") {
                {{callSetup}}
                {{Call(method.ReturnType, $"instance->{method.Name}({callArguments})", code)}}
                        }

                """
            );
        }

        return $$"""
                const Json& initial = input.get("arguments");
            {{setup}}
                auto* instance = new ::{{source.EntryPoint}}({{arguments}});
                out += '[';
                for (const Json& call : input.get("calls").items) {
                    const std::string& method = call.get("method").text;
                    const Json& values = call.get("arguments");
                    if (out.size() > 1) out += ',';
            {{cases}}
                }
                out += ']';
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
                        $"    auto argument{index} = stackduel::{code.Reader(parameter.Type)}({values}.items.at({index}));"
                )
            ),
            string.Join(", ", parameters.Select((_, index) => $"argument{index}"))
        );

    private static string Call(string returnType, string call, TypedCode code) =>
        returnType == "void"
            ? $"    {call};\n    out += \"null\";"
            : $"    stackduel::{code.Writer(returnType)}(out, {call});";

    private static string WriteReader(TypedCode code, TypeExpression type, int number)
    {
        string name = CppClasses.NameOf(type);
        string body = type switch
        {
            TypeExpression.Primitive { Name: "integer" } =>
                "return static_cast<int>(std::strtod(value.text.c_str(), nullptr));",
            TypeExpression.Primitive { Name: "decimal" } => "return std::strtod(value.text.c_str(), nullptr);",
            TypeExpression.Primitive { Name: "boolean" } => "return value.text == \"true\";",
            TypeExpression.Primitive => "return value.text;",
            TypeExpression.Nullable nullable =>
                $"if (value.kind == 'n') return std::nullopt;\n    return {code.Reader(nullable.Value)}(value);",
            TypeExpression.ListOf list =>
                $"{name} result;\n    for (const Json& item : value.items) result.push_back({code.Reader(list.Item)}(item));\n    return result;",
            TypeExpression.Custom custom => ReadCustom(code, code.Shape(custom.Name)),
            _ => throw new ArgumentOutOfRangeException(nameof(type)),
        };

        return $"{name} read{number}(const Json& value) {{\n    {body}\n}}\n";
    }

    private static string ReadCustom(TypedCode code, TypeShape shape)
    {
        if (shape.Encoding == ValueEncoding.Properties)
        {
            var fields = shape.Fields.Select(field => $"{code.Reader(field.Type)}(value.get(\"{field.Name}\"))");
            return $"if (value.kind == 'n') return nullptr;\n    return new ::{shape.Name}({string.Join(", ", fields)});";
        }

        string reader = code.Reader(shape.Value.Type);

        if (shape.Encoding == ValueEncoding.LinkedList)
            return $$"""
                ::{{shape.Name}}* head = nullptr;
                    for (auto item = value.items.rbegin(); item != value.items.rend(); ++item)
                        head = new ::{{shape.Name}}({{Create(shape, $"{reader}(*item)", "head")}});
                    return head;
                """;

        return $$"""
            std::vector<::{{shape.Name}}*> nodes;
                for (const Json& item : value.items)
                    nodes.push_back(item.kind == 'n' ? nullptr : new ::{{shape.Name}}({{Create(
                shape,
                $"{reader}(item)",
                "nullptr"
            )}}));
                std::size_t child = 1;
                for (auto* node : nodes) {
                    if (!node) continue;
                    if (child < nodes.size()) node->{{shape.Links[0].Name}} = nodes[child++];
                    if (child < nodes.size()) node->{{shape.Links[1].Name}} = nodes[child++];
                }
                return nodes.empty() ? nullptr : nodes[0];
            """;
    }

    private static string WriteWriter(TypedCode code, TypeExpression type, int number)
    {
        string body = type switch
        {
            TypeExpression.Primitive { Name: "integer" } => "out += std::to_string(value);",
            TypeExpression.Primitive { Name: "decimal" } => "write_double(out, value);",
            TypeExpression.Primitive { Name: "boolean" } => "out += value ? \"true\" : \"false\";",
            TypeExpression.Primitive => "write_string(out, value);",
            TypeExpression.Nullable nullable =>
                $"if (value) {code.Writer(nullable.Value)}(out, *value);\n    else out += \"null\";",
            TypeExpression.ListOf list => $$"""
                out += '[';
                    for (std::size_t i = 0; i < value.size(); i++) {
                        if (i > 0) out += ',';
                        {{code.Writer(list.Item)}}(out, value[i]);
                    }
                    out += ']';
                """,
            TypeExpression.Custom custom => WriteCustom(code, code.Shape(custom.Name)),
            _ => throw new ArgumentOutOfRangeException(nameof(type)),
        };

        return $"void write{number}(std::string& out, {CppClasses.NameOf(type)} const& value) {{\n    {body}\n}}\n";
    }

    private static string WriteCustom(TypedCode code, TypeShape shape)
    {
        if (shape.Encoding == ValueEncoding.Properties)
        {
            var fields = shape.Fields.Select(
                (field, index) =>
                    $"    out += \"{(index == 0 ? "" : ",")}\\\"{field.Name}\\\":\";\n    {code.Writer(field.Type)}(out, value->{field.Name});\n"
            );
            return $"if (!value) {{\n        out += \"null\";\n        return;\n    }}\n    out += '{{';\n{string.Concat(fields)}    out += '}}';";
        }

        string writer = code.Writer(shape.Value.Type);

        if (shape.Encoding == ValueEncoding.LinkedList)
            return $$"""
                std::set<const void*> seen;
                    out += '[';
                    for (auto* node = value; node; node = node->{{shape.Links[0].Name}}) {
                        visit(seen, node);
                        if (node != value) out += ',';
                        {{writer}}(out, node->{{shape.Value.Name}});
                    }
                    out += ']';
                """;

        return $$"""
            std::set<const void*> seen;
                std::vector<::{{shape.Name}}*> nodes{value};
                std::size_t last = 0;
                for (std::size_t i = 0; i < nodes.size(); i++) {
                    auto* node = nodes[i];
                    if (!node) continue;
                    visit(seen, node);
                    last = i + 1;
                    nodes.push_back(node->{{shape.Links[0].Name}});
                    nodes.push_back(node->{{shape.Links[1].Name}});
                }
                out += '[';
                for (std::size_t i = 0; i < last; i++) {
                    if (i > 0) out += ',';
                    if (nodes[i]) {{writer}}(out, nodes[i]->{{shape.Value.Name}});
                    else out += "null";
                }
                out += ']';
            """;
    }

    private static string Create(TypeShape shape, string value, string link) =>
        string.Join(", ", shape.Fields.Select(field => field.IsLink ? link : value));
}
