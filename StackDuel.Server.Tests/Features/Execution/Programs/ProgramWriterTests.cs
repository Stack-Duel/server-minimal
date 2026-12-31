using StackDuel.Server.Features.Execution.Programs;
using StackDuel.Server.Features.Problems.Contracts;
using StackDuel.Server.Features.Problems.Domain.Enums;

namespace StackDuel.Server.Tests.Features.Execution.Programs;

public sealed class ProgramWriterTests
{
    private static readonly CustomType ListNode = new(
        "ListNode",
        ValueEncoding.LinkedList,
        [new("val", "integer"), new("next", "ListNode?")],
        []
    );

    private static readonly CustomType TreeNode = new(
        "TreeNode",
        ValueEncoding.BinaryTree,
        [new("val", "integer"), new("left", "TreeNode?"), new("right", "TreeNode?")],
        []
    );

    private static readonly CustomType Person = new(
        "Person",
        ValueEncoding.Properties,
        [new("fullName", "string"), new("friends", "Person[]"), new("age", "integer?")],
        []
    );

    [Theory]
    [InlineData("javascript")]
    [InlineData("python")]
    [InlineData("java")]
    [InlineData("cpp")]
    public async Task EveryType_SurvivesARoundTrip(string language)
    {
        (string Type, string Java, string Cpp, string[] Values)[] cases =
        [
            ("integer", "int", "int", ["-2147483648", "7"]),
            ("decimal", "double", "double", ["0.1", "-3.5", "1e-7", "4"]),
            ("boolean", "boolean", "bool", ["true", "false"]),
            ("string", "String", "string", ["\"\"", "\"a \\\"b\\\" \\\\ \\n\\t\\u0001 é 😀\""]),
            ("integer?", "Integer", "optional<int>", ["null", "3"]),
            ("string?[]", "String[]", "vector<optional<string>>", ["[null, \"a\"]"]),
            ("integer[][]", "int[][]", "vector<vector<int>>", ["[]", "[[], [1, 2]]"]),
            ("boolean[]", "boolean[]", "vector<bool>", ["[true, false]"]),
            ("ListNode?", "ListNode", "ListNode*", ["[]", "[1, 2, 3]"]),
            ("ListNode?[]", "ListNode[]", "vector<ListNode*>", ["[[1], [], [2, 3]]"]),
            ("TreeNode?", "TreeNode", "TreeNode*", ["[]", "[3, 9, 20, null, null, 15, 7]", "[1, null, 2, null, 3]"]),
            (
                "Person",
                "Person",
                "Person*",
                ["""{"fullName": "Ada", "friends": [{"fullName": "Lin", "friends": [], "age": 4}], "age": null}"""]
            ),
        ];

        string program = ProgramWriter.Write(
            Function(language, "Echo", [], null) with
            {
                TestType = TestType.Class,
                Methods =
                [
                    .. cases.Select(
                        (each, index) => new MethodSignature($"echo{index}", [new("value", each.Type)], each.Type)
                    ),
                ],
            },
            EchoClass(language, [.. cases.Select(each => language == "java" ? each.Java : each.Cpp)]),
            ProgramRunner.Marker
        );
        var calls = cases.SelectMany(
            (each, index) => each.Values.Select(value => $$"""{"method": "echo{{index}}", "arguments": [{{value}}]}""")
        );

        ProgramRun run = await ProgramRunner.RunAsync(
            language,
            program,
            $$"""{"arguments": [], "calls": [{{string.Join(",", calls)}}]}"""
        );

        Assert.Equal("", run.Errors);
        string expected = $"[{string.Join(",", cases.SelectMany(each => each.Values))}]";
        Assert.True(OutputComparer.Matches(TestType.Class, expected, run.Result), run.Result);
    }

    [Theory]
    [InlineData(
        "javascript",
        "function reverseList(head) { let last = null; while (head) { [head.next, last, head] = [last, head, head.next]; } console.log('done'); return last; }"
    )]
    [InlineData(
        "python",
        "def reverseList(head: ListNode | None) -> ListNode | None:\n    last = None\n    while head:\n        head.next, last, head = last, head, head.next\n    print('done')\n    return last"
    )]
    [InlineData(
        "java",
        "class Solution { public ListNode reverseList(ListNode head) { ListNode last = null; while (head != null) { ListNode next = head.next; head.next = last; last = head; head = next; } System.out.println(\"done\"); return last; } }"
    )]
    [InlineData(
        "cpp",
        "class Solution { public: ListNode* reverseList(ListNode* head) { ListNode* last = nullptr; while (head) { ListNode* next = head->next; head->next = last; last = head; head = next; } cout << \"done\\n\"; return last; } };"
    )]
    public async Task KeepsPrintedTextApartFromTheResult(string language, string code)
    {
        ProgramRun run = await RunFunctionAsync(language, "reverseList", "ListNode?", "ListNode?", code, "[[1, 2, 3]]");

        Assert.True(OutputComparer.Matches(TestType.Function, "[3, 2, 1]", run.Result), run.Errors);
        Assert.Equal("done\n", run.Logs);
    }

    [Theory]
    [InlineData("javascript", "\n\nfunction solve(value) { throw new Error('boom'); }", "solution.js:3")]
    [InlineData("python", "\n\ndef solve(value): raise ValueError('boom')", "\"solution.py\", line 3")]
    [InlineData(
        "java",
        "\n\nclass Solution { int solve(int value) { throw new IllegalStateException(\"boom\"); } }",
        "Main.java:3"
    )]
    [InlineData("cpp", "\n\nclass Solution { public: int solve(int value) { return missing; } };", "solution.cpp:3")]
    public async Task ErrorsPointAtThePlayersLine(string language, string code, string location)
    {
        ProgramRun run = await RunFunctionAsync(language, "solve", "integer", "integer", code, "[1]");

        Assert.NotEqual(0, run.ExitCode);
        Assert.Null(run.Result);
        Assert.Contains(location, run.Errors, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("javascript", "function solve(value) { value.next = value; return value; }")]
    [InlineData("python", "def solve(value):\n    value.next = value\n    return value")]
    [InlineData("java", "class Solution { ListNode solve(ListNode value) { value.next = value; return value; } }")]
    [InlineData(
        "cpp",
        "class Solution { public: ListNode* solve(ListNode* value) { value->next = value; return value; } };"
    )]
    public async Task AReturnedCycle_IsAnError_NotAnEndlessLoop(string language, string code)
    {
        ProgramRun run = await RunFunctionAsync(language, "solve", "ListNode?", "ListNode?", code, "[[1]]");

        Assert.NotEqual(0, run.ExitCode);
        Assert.Contains("cycle", run.Errors, StringComparison.Ordinal);
    }

    [Fact]
    public async Task PythonNames_CanBeWrittenInSnakeCase()
    {
        ProgramSource source = Function("python", "Counter", [], null) with
        {
            TestType = TestType.Class,
            Methods = [new("addAll", [new("people", "Person[]")], "void"), new("currentTotal", [], "integer")],
        };
        const string code = """
            from dataclasses import dataclass


            @dataclass
            class Counter:
                total: int = 0

                def add_all(self, people):
                    self.total += sum(len(person.full_name) for person in people)

                def current_total(self):
                    return self.total
            """;

        ProgramRun run = await ProgramRunner.RunAsync(
            "python",
            ProgramWriter.Write(source, code, ProgramRunner.Marker),
            """
            {"arguments": [], "calls": [
                {"method": "addAll", "arguments": [[{"fullName": "Ada", "friends": [], "age": 1}]]},
                {"method": "currentTotal", "arguments": []}
            ]}
            """
        );

        Assert.Equal("[null, 3]", run.Result);
    }

    [Fact]
    public void TextProblems_RunThePlayersCodeAsIs() =>
        Assert.Equal(
            "print(input())",
            ProgramWriter.Write(
                Function("python", "", [], null) with
                {
                    TestType = TestType.Stdio,
                },
                "print(input())",
                ""
            )
        );

    [Fact]
    public void RefusesWhatItCannotRun()
    {
        CustomType graph = ListNode with { Encoding = ValueEncoding.Graph };
        CustomType noValue = ListNode with { Fields = [new("next", "ListNode?")] };

        Assert.Throws<UnsupportedProgramException>(() =>
            ProgramWriter.Write(Function("csharp", "a", [], "integer"), "", "")
        );
        Assert.Throws<UnsupportedProgramException>(() => TypeShape.From(graph));
        Assert.Throws<UnsupportedProgramException>(() => TypeShape.From(noValue));
    }

    private static Task<ProgramRun> RunFunctionAsync(
        string language,
        string name,
        string parameterType,
        string returnType,
        string code,
        string input
    ) =>
        ProgramRunner.RunAsync(
            language,
            ProgramWriter.Write(
                Function(language, name, [new("value", parameterType)], returnType),
                code,
                ProgramRunner.Marker
            ),
            input
        );

    private static ProgramSource Function(
        string language,
        string name,
        IReadOnlyList<TypedName> parameters,
        string? returnType
    ) =>
        new(
            language,
            TestType.Function,
            name,
            parameters,
            returnType,
            [],
            [new(ListNode, null), new(TreeNode, null), new(Person, null)]
        );

    private static string EchoClass(string language, string[] types)
    {
        var methods = types.Select(
            (type, index) =>
                language switch
                {
                    "javascript" => $"  echo{index}(value) {{ return value; }}",
                    "python" => $"    def echo{index}(self, value): return value",
                    _ => $"  {type} echo{index}({type} value) {{ return value; }}",
                }
        );
        string body = string.Join("\n", methods);

        return language switch
        {
            "python" => $"class Echo:\n{body}",
            "cpp" => $"class Echo {{ public:\n{body}\n}};",
            _ => $"class Echo {{\n{body}\n}}",
        };
    }
}
