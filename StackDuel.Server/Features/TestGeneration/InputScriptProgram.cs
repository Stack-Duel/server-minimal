using System.Text.Json;
using System.Text.Json.Serialization;

namespace StackDuel.Server.Features.TestGeneration;

internal sealed record InputScriptPlan(string Code, string Marker, bool IsGenerator, bool IsClass, string Seed);

internal sealed record InputScriptCase(long Index, JsonElement Input);

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(InputScriptPlan))]
[JsonSerializable(typeof(InputScriptCase[]))]
internal sealed partial class InputScriptJsonContext : JsonSerializerContext;

internal static class InputScriptProgram
{
    public const long StreamOffset = 1L << 32;

    private const string PlanPlaceholder = "__PLAN__";

    private const string JavaScript = """
        const vm = require("vm");
        const fs = require("fs");

        const plan = JSON.parse(Buffer.from("__PLAN__", "base64").toString("utf8"));
        const cases = JSON.parse(fs.readFileSync(0, "utf8"));
        const wrap = (value) => BigInt.asUintN(64, value);
        const increment = 0x9e3779b97f4a7c15n;

        function mix(value) {
          value = wrap((value ^ (value >> 30n)) * 0xbf58476d1ce4e5b9n);
          value = wrap((value ^ (value >> 27n)) * 0x94d049bb133111ebn);
          return value ^ (value >> 31n);
        }

        class SeededRandom {
          #state;

          constructor(seed, index) {
            this.#state = mix(wrap(BigInt(seed) + increment)) ^ mix(wrap((BigInt(index) + 1n) * increment));
          }

          #next() {
            this.#state = wrap(this.#state + increment);
            return mix(this.#state);
          }

          between(minimum, maximum) {
            if (!Number.isSafeInteger(minimum) || !Number.isSafeInteger(maximum) || minimum > maximum)
              throw new RangeError(`random.between needs two whole numbers in order, not ${minimum} and ${maximum}.`);
            const count = BigInt(maximum) - BigInt(minimum) + 1n;
            const unusable = wrap(-count) % count;
            let value = this.#next();
            while (value < unusable) value = this.#next();
            return Number(BigInt(minimum) + (value % count));
          }

          choice(items) {
            return items[this.between(0, items.length - 1)];
          }

          shuffle(items) {
            const shuffled = [...items];
            for (let last = shuffled.length - 1; last > 0; last--) {
              const other = this.between(0, last);
              [shuffled[last], shuffled[other]] = [shuffled[other], shuffled[last]];
            }
            return shuffled;
          }
        }

        const name = plan.isGenerator ? "generate" : "isValid";
        const results = cases.map(({ index, input }) => {
          const run = vm.runInThisContext(`(function () {${plan.code}\nreturn ${name};\n})`, { filename: "script.js" })();
          const values = plan.isClass ? [input.arguments, input.calls] : input;
          if (!plan.isGenerator) {
            const answer = run(...values);
            if (typeof answer !== "boolean") throw new TypeError("isValid has to return true or false.");
            return answer;
          }
          const made = run(new SeededRandom(plan.seed, index), ...values);
          if (!Array.isArray(made) || made.length !== values.length)
            throw new TypeError(`generate has to return a list of ${values.length} values.`);
          return plan.isClass ? { arguments: made[0], calls: made[1] } : made;
        });

        const output = Buffer.from(`\n${plan.marker}${JSON.stringify(results)}\n`);
        for (let offset = 0; offset < output.length; ) offset += fs.writeSync(1, output, offset);
        process.exit(0);
        """;

    private const string Python = """"
        import base64
        import json
        import linecache
        import sys
        import traceback

        plan = json.loads(base64.b64decode("__PLAN__"))
        cases = json.loads(sys.stdin.buffer.read())
        LIMIT = (1 << 64) - 1
        INCREMENT = 0x9E3779B97F4A7C15


        def mix(value):
            value = ((value ^ (value >> 30)) * 0xBF58476D1CE4E5B9) & LIMIT
            value = ((value ^ (value >> 27)) * 0x94D049BB133111EB) & LIMIT
            return value ^ (value >> 31)


        class SeededRandom:
            def __init__(self, seed, index):
                self._state = mix((seed + INCREMENT) & LIMIT) ^ mix(((index + 1) * INCREMENT) & LIMIT)

            def _next(self):
                self._state = (self._state + INCREMENT) & LIMIT
                return mix(self._state)

            def between(self, minimum, maximum):
                if type(minimum) is not int or type(maximum) is not int or minimum > maximum:
                    raise ValueError(
                        f"random.between needs two whole numbers in order, not {minimum} and {maximum}."
                    )
                count = maximum - minimum + 1
                unusable = (LIMIT + 1 - count) % count
                value = self._next()
                while value < unusable:
                    value = self._next()
                return minimum + value % count

            def choice(self, items):
                return items[self.between(0, len(items) - 1)]

            def shuffle(self, items):
                shuffled = list(items)
                for last in range(len(shuffled) - 1, 0, -1):
                    other = self.between(0, last)
                    shuffled[last], shuffled[other] = shuffled[other], shuffled[last]
                return shuffled


        linecache.cache["script.py"] = (len(plan["code"]), None, plan["code"].splitlines(True), "script.py")


        def run(case):
            script = {"__name__": "script"}
            exec(compile(plan["code"], "script.py", "exec"), script)
            given = case["input"]
            values = [given["arguments"], given["calls"]] if plan["isClass"] else given
            if not plan["isGenerator"]:
                answer = script["is_valid"](*values)
                if type(answer) is not bool:
                    raise TypeError("is_valid has to return True or False.")
                return answer
            count = len(values)
            made = script["generate"](SeededRandom(int(plan["seed"]), case["index"]), *values)
            if not isinstance(made, (list, tuple)) or len(made) != count:
                raise TypeError(f"generate has to return a list of {count} values.")
            return {"arguments": made[0], "calls": made[1]} if plan["isClass"] else made


        try:
            output = json.dumps([run(case) for case in cases])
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

    public static string Write(string language, InputScriptPlan plan)
    {
        string program = language switch
        {
            "javascript" => JavaScript,
            "python" => Python,
            _ => throw new TestGenerationException($"Checks and generators cannot be written in {language} yet."),
        };
        byte[] json = JsonSerializer.SerializeToUtf8Bytes(plan, InputScriptJsonContext.Default.InputScriptPlan);

        return program.Replace(PlanPlaceholder, Convert.ToBase64String(json), StringComparison.Ordinal);
    }
}
