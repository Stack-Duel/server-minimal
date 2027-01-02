using System.Text.Json.Nodes;
using StackDuel.Server.Features.Problems.Contracts;
using StackDuel.Server.Features.Problems.Domain.Enums;
using StackDuel.Server.Features.Problems.Domain.ValueObjects;
using StackDuel.Server.Features.Problems.Generation;

namespace StackDuel.Server.Tests.Features.Problems.Generation;

public sealed class InputGeneratorTests
{
    private const long Seed = 20270102;
    private const int Cases = 300;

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

    private static readonly CustomType Employee = new(
        "Employee",
        ValueEncoding.Properties,
        [new("name", "string"), new("reports", "Employee[]")],
        []
    );

    [Fact]
    public void KeepsTheSameInputs_ForTheSameSeed()
    {
        InputSpecification specification = Function(
            [new("nums", "integer[]"), new("word", "string")],
            Range("length", "nums", 3, 5),
            Range("value", "nums[i]", -100, 100),
            Range("length", "word", 4, 8),
            Characters("word", "lowercase_letters")
        );

        string[] inputs = [.. Enumerable.Range(0, 3).Select(index => Json(specification, index))];

        Assert.Equal(
            """[[-38,84,-8,-96],"nlwmko"];[[92,54,-80],"blrtpkz"];[[-49,23,-100],"fomcnm"]""",
            string.Join(';', inputs)
        );
    }

    [Fact]
    public void GivesDifferentInputs_ForDifferentSeedsAndCases()
    {
        InputSpecification specification = Function([new("n", "integer")], Range("value", "n", 0, int.MaxValue));

        string[] cases = [.. Enumerable.Range(0, Cases).Select(index => Json(specification, index))];

        Assert.True(cases.Distinct().Count() > Cases / 2);
        Assert.NotEqual(
            cases,
            Enumerable.Range(0, Cases).Select(index => InputGenerator.Generate(specification, 1, index).ToJsonString())
        );
    }

    [Theory]
    [InlineData("ascending")]
    [InlineData("descending")]
    public void SortsDistinctValues(string direction)
    {
        InputSpecification specification = Function(
            [new("nums", "integer[]")],
            Range("length", "nums", 2, 50),
            Range("value", "nums[i]", 1, 20),
            new("order", "nums", null, null, null, null, Direction: direction),
            Rule("unique", "nums")
        );

        Assert.All(Inputs(specification), input =>
        {
            int[] nums = Numbers(input[0]);
            Assert.InRange(nums.Length, 2, 20);
            Assert.All(nums, number => Assert.InRange(number, 1, 20));
            Assert.Equal(nums.Distinct(), nums);
            Assert.Equal(direction == "ascending" ? nums.Order() : nums.OrderDescending(), nums);
        });
    }

    [Fact]
    public void LimitsAnInputByAnother_WhateverTheirOrder()
    {
        InputSpecification specification = Function(
            [new("k", "integer"), new("nums", "integer[]"), new("weights", "integer[]")],
            new("value", "k", 1, null, null, null, MaximumSubject: "nums.length"),
            Range("length", "nums", 1, 10),
            Range("value", "nums[i]", 0, 9),
            new("length", "weights", null, null, null, null, "nums.length", "nums.length"),
            new("value", "weights[i]", 0, null, null, null, MaximumSubject: "k")
        );

        Assert.All(Inputs(specification), input =>
        {
            int k = input[0]!.GetValue<int>();
            int count = Numbers(input[1]).Length;
            Assert.InRange(k, 1, count);
            Assert.Equal(count, Numbers(input[2]).Length);
            Assert.All(Numbers(input[2]), weight => Assert.InRange(weight, 0, k));
        });
    }

    [Fact]
    public void BuildsAGridOfChoices()
    {
        InputSpecification specification = Function(
            [new("grid", "integer[][]")],
            Range("length", "grid", 1, 6),
            Range("length", "grid[i]", 1, 6),
            Rule("same_lengths", "grid"),
            new("choices", "grid[i][j]", null, null, null, null, Choices: "[0, 1]")
        );
        HashSet<int> widths = [];

        Assert.All(Inputs(specification), input =>
        {
            int[][] rows = [.. input[0]!.AsArray().Select(Numbers)];
            widths.Add(Assert.Single(rows.Select(row => row.Length).Distinct()));
            Assert.All(rows.SelectMany(row => row), cell => Assert.InRange(cell, 0, 1));
        });
        Assert.Equal(6, widths.Count);
    }

    [Fact]
    public void BuildsSearchTrees()
    {
        InputSpecification specification = Function(
            [new("root", "TreeNode?")],
            Range("nodes", "root", 0, 30),
            Range("value", "TreeNode.val", -50, 50),
            Rule("search_tree", "root")
        ) with
        {
            Types = [TreeNode],
        };
        HashSet<int> sizes = [];

        Assert.All(Inputs(specification), input =>
        {
            int[] values = InOrder(input[0]!.AsArray());
            sizes.Add(values.Length);
            Assert.Equal(input[0]!.AsArray().Count(node => node is not null), values.Length);
            Assert.Equal(values.Distinct().Order(), values);
        });
        Assert.Contains(0, sizes);
        Assert.Contains(30, sizes);
    }

    [Fact]
    public void BuildsSortedLinkedLists()
    {
        InputSpecification specification = Function(
            [new("head", "ListNode?")],
            Range("nodes", "head", 0, 10),
            Range("value", "ListNode.val", -50, 50),
            new("order", "head", null, null, null, null, Direction: "ascending")
        ) with
        {
            Types = [ListNode],
        };

        Assert.All(Inputs(specification), input => Assert.Equal(Numbers(input[0]).Order(), Numbers(input[0])));
    }

    [Fact]
    public void NestsObjects_NoDeeperThanTheirLimit()
    {
        InputSpecification specification = Function(
            [new("employees", "Employee[]")],
            Range("length", "employees", 1, 3),
            Range("length", "Employee.name", 1, 5),
            Characters("Employee.name", "letters"),
            Range("length", "Employee.reports", 0, 2),
            new("depth", "Employee", null, 3, null, null)
        ) with
        {
            Types = [Employee],
        };

        int[] depths = [.. Inputs(specification).Select(input => Depth(input[0]!.AsArray()))];

        Assert.Equal(1, depths.Min());
        Assert.Equal(3, depths.Max());
    }

    [Fact]
    public void GeneratesConstructorValuesAndCalls_ForAClass()
    {
        InputSpecification specification = new(
            TestType.Class,
            [new("capacity", "integer")],
            [
                new MethodSignature("put", [new("key", "integer"), new("value", "integer")], "void"),
                new MethodSignature("get", [new("key", "integer")], "integer"),
            ],
            [],
            [
                Range("value", "capacity", 1, 5),
                new("value", "key", 0, null, null, null, MaximumSubject: "capacity"),
                Range("value", "value", 0, 100),
                Range("value", "get.key", 50, 60),
                Range("calls", null, 1, 20),
            ]
        );
        HashSet<string> methods = [];

        for (int index = 0; index < Cases; index++)
        {
            JsonNode input = InputGenerator.Generate(specification, Seed, index);
            int capacity = Numbers(input["arguments"])[0];
            JsonArray calls = input["calls"]!.AsArray();

            Assert.InRange(capacity, 1, 5);
            Assert.InRange(calls.Count, 1, 20);

            foreach (JsonNode? call in calls)
            {
                string method = call!["method"]!.GetValue<string>();
                int[] arguments = Numbers(call["arguments"]);
                methods.Add(method);
                Assert.Equal(method == "put" ? 2 : 1, arguments.Length);
                Assert.InRange(arguments[0], method == "put" ? 0 : 50, method == "put" ? capacity : 60);
            }
        }

        Assert.Equal(2, methods.Count);
    }

    [Fact]
    public void WritesText_FromATemplate()
    {
        InputSpecification specification = new(
            TestType.Stdio,
            [new("nums", "integer[]"), new("word", "string")],
            [],
            [],
            [
                Range("length", "nums", 3, 3),
                Range("value", "nums[i]", 7, 7),
                Range("length", "word", 2, 2),
                new("choices", "word", null, null, null, null, Choices: "[\"up\"]"),
            ],
            "{nums.length}\n{nums}\n{word}\n"
        );

        Assert.Equal("3\n7 7 7\nup\n", InputGenerator.Generate(specification, Seed, 0).GetValue<string>());
    }

    [Theory]
    [InlineData("integer[]", "Add a 'length' constraint for 'nums'.")]
    [InlineData("integer", "Add a 'value' constraint for 'nums'.")]
    [InlineData("Missing", "The type 'Missing' is not known.")]
    public void SaysWhichConstraintIsMissing(string type, string expected)
    {
        var exception = Assert.Throws<InputGenerationException>(() => Json(Function([new("nums", type)]), 0));

        Assert.Equal(expected, exception.Message);
    }

    [Fact]
    public void RefusesMoreDistinctValuesThanExist()
    {
        InputSpecification specification = Function(
            [new("nums", "integer[]")],
            Range("length", "nums", 5, 9),
            Range("value", "nums[i]", 1, 4),
            Rule("unique", "nums")
        );

        Assert.Throws<InputGenerationException>(() => Json(specification, 0));
    }

    [Fact]
    public void RefusesInputsThatLimitEachOther()
    {
        InputSpecification specification = Function(
            [new("a", "integer"), new("b", "integer")],
            new("value", "a", 1, null, null, null, MaximumSubject: "b"),
            new("value", "b", 1, null, null, null, MaximumSubject: "a")
        );

        var exception = Assert.Throws<InputGenerationException>(() => Json(specification, 0));

        Assert.Equal("These inputs limit each other: a, b.", exception.Message);
    }

    private static InputSpecification Function(
        IReadOnlyList<TypedName> parameters,
        params ProblemConstraint[] constraints
    ) => new(TestType.Function, parameters, [], [], constraints);

    private static ProblemConstraint Range(string kind, string? subject, decimal minimum, decimal maximum) =>
        new(kind, subject, minimum, maximum, null, null);

    private static ProblemConstraint Characters(string subject, string characters) =>
        new("characters", subject, null, null, characters, null);

    private static ProblemConstraint Rule(string kind, string subject) => new(kind, subject, null, null, null, null);

    private static string Json(InputSpecification specification, int index) =>
        InputGenerator.Generate(specification, Seed, index).ToJsonString();

    private static JsonArray[] Inputs(InputSpecification specification) =>
        [.. Enumerable.Range(0, Cases).Select(index => JsonNode.Parse(Json(specification, index))!.AsArray())];

    private static int[] Numbers(JsonNode? values) =>
        [.. JsonNode.Parse(values!.ToJsonString())!.AsArray().Select(value => value!.GetValue<int>())];

    private static int Depth(JsonArray employees) =>
        employees.Count == 0 ? 0 : 1 + employees.Max(employee => Depth(employee!["reports"]!.AsArray()));

    private static int[] InOrder(JsonArray nodes)
    {
        List<(int Value, int Left, int Right)> tree = [];
        Dictionary<int, int> positions = [];
        int child = 1;

        for (int index = 0; index < nodes.Count; index++)
        {
            if (nodes[index] is not { } node)
                continue;

            positions[index] = tree.Count;
            tree.Add((node.GetValue<int>(), child++, child++));
        }

        return [.. Walk(0)];

        IEnumerable<int> Walk(int index) =>
            positions.TryGetValue(index, out int position)
                ? [.. Walk(tree[position].Left), tree[position].Value, .. Walk(tree[position].Right)]
                : [];
    }
}
