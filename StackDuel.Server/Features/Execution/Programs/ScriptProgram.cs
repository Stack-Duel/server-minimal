using System.Text.Json;
using System.Text.Json.Serialization;
using StackDuel.Server.Features.Problems.Contracts;
using StackDuel.Server.Features.Problems.Domain.Enums;

namespace StackDuel.Server.Features.Execution.Programs;

internal sealed record ScriptPlan(
    string Code,
    string ProvidedCode,
    string Marker,
    bool IsClass,
    bool IsBatch,
    string? EntryPoint,
    IReadOnlyList<TypedName> Parameters,
    string? ReturnType,
    Dictionary<string, MethodSignature> Methods,
    Dictionary<string, ScriptType> Types
);

internal sealed record ScriptType(ValueEncoding Encoding, IReadOnlyList<ScriptField> Fields);

internal sealed record ScriptField(string Name, string Type, bool IsLink);

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(ScriptPlan))]
internal sealed partial class ScriptPlanJsonContext : JsonSerializerContext;

internal static class ScriptProgram
{
    private const string PlanPlaceholder = "__PLAN__";

    private const string JavaScript = """
        const vm = require("vm");
        const fs = require("fs");

        const plan = JSON.parse(Buffer.from("__PLAN__", "base64").toString("utf8"));
        const input = JSON.parse(fs.readFileSync(0, "utf8"));
        const evaluate = (code, filename) => vm.runInThisContext(code, { filename });

        function parse(type) {
          if (type.endsWith("[]")) return { item: type.slice(0, -2) };
          const name = type.replace(/\?$/, "");
          return { custom: plan.types[name], name, base: name === type ? null : name };
        }

        function build(type, name, values) {
          return new (evaluate(name, "provided.js"))(...type.fields.map((field) => values[field.name]));
        }

        const readers = {
          Properties(type, name, value) {
            if (value === null) return null;
            const values = {};
            for (const field of type.fields) values[field.name] = read(field.type, value[field.name]);
            return build(type, name, values);
          },
          LinkedList(type, name, value) {
            const next = type.fields.find((field) => field.isLink).name;
            const own = type.fields.find((field) => !field.isLink);
            let head = null;
            for (const item of [...(value ?? [])].reverse())
              head = build(type, name, { [own.name]: read(own.type, item), [next]: head });
            return head;
          },
          BinaryTree(type, name, value) {
            const links = type.fields.filter((field) => field.isLink).map((field) => field.name);
            const own = type.fields.find((field) => !field.isLink);
            const nodes = (value ?? []).map((item) =>
              item === null
                ? null
                : build(type, name, { [own.name]: read(own.type, item), [links[0]]: null, [links[1]]: null }),
            );
            let child = 1;
            for (const node of nodes)
              if (node) for (const link of links) node[link] = nodes[child++] ?? null;
            return nodes[0] ?? null;
          },
        };

        function read(type, value) {
          const { item, custom, name } = parse(type);
          if (item) return value === null ? null : value.map((each) => read(item, each));
          return custom ? readers[custom.encoding](custom, name, value) : value;
        }

        const visit = (seen, node) => {
          if (seen.has(node)) throw new Error("The returned value contains a cycle.");
          seen.add(node);
        };

        const writers = {
          Properties(type, value) {
            if (value === null || value === undefined) return null;
            return Object.fromEntries(type.fields.map((field) => [field.name, write(field.type, value[field.name])]));
          },
          LinkedList(type, value) {
            const next = type.fields.find((field) => field.isLink).name;
            const own = type.fields.find((field) => !field.isLink);
            const items = [];
            const seen = new Set();
            for (let node = value; node; node = node[next]) {
              visit(seen, node);
              items.push(write(own.type, node[own.name]));
            }
            return items;
          },
          BinaryTree(type, value) {
            const links = type.fields.filter((field) => field.isLink).map((field) => field.name);
            const own = type.fields.find((field) => !field.isLink);
            const items = [];
            const seen = new Set();
            const queue = [value];
            for (const node of queue) {
              if (!node) {
                items.push(null);
                continue;
              }
              visit(seen, node);
              items.push(write(own.type, node[own.name]));
              for (const link of links) queue.push(node[link]);
            }
            while (items.length > 0 && items.at(-1) === null) items.pop();
            return items;
          },
        };

        function write(type, value) {
          if (type === "void") return null;
          const { item, custom } = parse(type);
          if (item) return Array.isArray(value) ? value.map((each) => write(item, each)) : (value ?? null);
          return custom ? writers[custom.encoding](custom, value) : (value ?? null);
        }

        const readAll = (parameters, values) => parameters.map(({ type }, index) => read(type, values[index]));

        Object.assign(globalThis, { require, module, exports });
        evaluate(plan.providedCode, "provided.js");
        evaluate(plan.code, "solution.js");
        const entry = evaluate(plan.entryPoint, "solution.js");

        let result;
        if (plan.isClass) {
          const instance = new entry(...readAll(plan.parameters, input.arguments));
          result = input.calls.map((call) => {
            const method = plan.methods[call.method];
            return write(method.returnType, instance[call.method](...readAll(method.parameters, call.arguments)));
          });
        } else {
          result = write(plan.returnType, entry(...readAll(plan.parameters, input)));
        }

        const output = Buffer.from(`\n${plan.marker}${JSON.stringify(result)}\n`);
        for (let offset = 0; offset < output.length; ) offset += fs.writeSync(1, output, offset);
        process.exit(0);
        """;

    private const string Python = """"
        import base64
        import json
        import linecache
        import sys
        import traceback
        import types

        plan = json.loads(base64.b64decode("__PLAN__"))
        arguments = json.loads(sys.stdin.buffer.read())
        solution = types.ModuleType("solution")
        sys.modules["solution"] = solution


        def member(owner, name):
            if hasattr(owner, name):
                return name
            wanted = name.replace("_", "").lower()
            names = [each for each in dir(owner) if each.replace("_", "").lower() == wanted]
            return names[0] if names else name


        def get(owner, name):
            return getattr(owner, member(owner, name))


        def split(shape):
            own = next(field for field in shape["fields"] if not field["isLink"])
            return own, [field["name"] for field in shape["fields"] if field["isLink"]]


        def build(name, shape, values):
            return getattr(solution, name)(*[values.get(field["name"]) for field in shape["fields"]])


        def read_custom(name, shape, value):
            if shape["encoding"] == "Properties":
                if value is None:
                    return None
                return build(name, shape, {f["name"]: read(f["type"], value.get(f["name"])) for f in shape["fields"]})
            own, links = split(shape)
            if shape["encoding"] == "LinkedList":
                head = None
                for item in reversed(value or []):
                    head = build(name, shape, {own["name"]: read(own["type"], item), links[0]: head})
                return head
            nodes = [
                None if item is None else build(name, shape, {own["name"]: read(own["type"], item)})
                for item in value or []
            ]
            children = iter(nodes[1:])
            for node in nodes:
                if node is not None:
                    for link in links:
                        setattr(node, member(node, link), next(children, None))
            return nodes[0] if nodes else None


        def read(kind, value):
            if kind.endswith("[]"):
                return None if value is None else [read(kind[:-2], item) for item in value]
            name = kind.removesuffix("?")
            if name in plan["types"]:
                return read_custom(name, plan["types"][name], value)
            return float(value) if name == "decimal" and value is not None else value


        def visit(seen, node):
            if id(node) in seen:
                raise ValueError("The returned value contains a cycle.")
            seen.add(id(node))


        def write_custom(shape, value):
            if shape["encoding"] == "Properties":
                if value is None:
                    return None
                return {field["name"]: write(field["type"], get(value, field["name"])) for field in shape["fields"]}
            own, links = split(shape)
            items, seen = [], set()
            if shape["encoding"] == "LinkedList":
                while value is not None:
                    visit(seen, value)
                    items.append(write(own["type"], get(value, own["name"])))
                    value = get(value, links[0])
                return items
            queue = [value]
            for node in queue:
                if node is None:
                    items.append(None)
                    continue
                visit(seen, node)
                items.append(write(own["type"], get(node, own["name"])))
                queue.extend(get(node, link) for link in links)
            while items and items[-1] is None:
                items.pop()
            return items


        def write(kind, value):
            if kind == "void":
                return None
            if kind.endswith("[]"):
                return [write(kind[:-2], item) for item in value] if isinstance(value, (list, tuple)) else value
            shape = plan["types"].get(kind.removesuffix("?"))
            return value if shape is None else write_custom(shape, value)


        def read_all(parameters, values):
            return [read(parameter["type"], value) for parameter, value in zip(parameters, values)]


        def load(code, filename):
            linecache.cache[filename] = (len(code), None, code.splitlines(True), filename)
            exec(compile(code, filename, "exec"), solution.__dict__)


        blank = dict(solution.__dict__)


        def run(arguments):
            solution.__dict__.clear()
            solution.__dict__.update(blank)
            load(plan["providedCode"], "provided.py")
            load(plan["code"], "solution.py")
            entry = getattr(solution, plan["entryPoint"])
            if not plan["isClass"]:
                return write(plan["returnType"], entry(*read_all(plan["parameters"], arguments)))
            instance = entry(*read_all(plan["parameters"], arguments["arguments"]))
            results = []
            for call in arguments["calls"]:
                method = plan["methods"][call["method"]]
                value = get(instance, call["method"])(*read_all(method["parameters"], call["arguments"]))
                results.append(write(method["returnType"], value))
            return results


        try:
            output = json.dumps([run(each) for each in arguments] if plan["isBatch"] else run(arguments))
        except Exception as error:
            trace = error.__traceback__
            while trace is not None and trace.tb_frame.f_code.co_filename == run.__code__.co_filename:
                trace = trace.tb_next
            sys.stdout.flush()
            traceback.print_exception(type(error), error, trace)
            sys.exit(1)

        sys.stdout.flush()
        sys.__stdout__.write(f"\n{plan['marker']}{output}\n")
        sys.__stdout__.flush()
        """";

    public static string WriteJavaScript(ProgramSource source, string playerCode, string marker) =>
        Fill(JavaScript, source, playerCode, marker);

    public static string WritePython(ProgramSource source, string playerCode, string marker) =>
        Fill(Python, source, playerCode, marker);

    public static string WritePythonBatch(ProgramSource source, string code, string marker) =>
        Fill(Python, source, code, marker, isBatch: true);

    private static string Fill(
        string program,
        ProgramSource source,
        string playerCode,
        string marker,
        bool isBatch = false
    )
    {
        ScriptPlan plan = new(
            playerCode,
            source.ProvidedCode,
            marker,
            source.TestType == TestType.Class,
            isBatch,
            source.EntryPoint,
            source.Parameters,
            source.ReturnType,
            source.Methods.ToDictionary(method => method.Name),
            source
                .Types.Select(type => TypeShape.From(type.Type))
                .Zip(source.Types)
                .ToDictionary(
                    pair => pair.First.Name,
                    pair => new ScriptType(
                        pair.First.Encoding,
                        [
                            .. pair.First.Fields.Zip(pair.Second.Type.Fields, (field, declared) =>
                                new ScriptField(field.Name, declared.Type, field.IsLink)
                            ),
                        ]
                    )
                )
        );
        byte[] json = JsonSerializer.SerializeToUtf8Bytes(plan, ScriptPlanJsonContext.Default.ScriptPlan);

        return program.Replace(PlanPlaceholder, Convert.ToBase64String(json), StringComparison.Ordinal);
    }
}
