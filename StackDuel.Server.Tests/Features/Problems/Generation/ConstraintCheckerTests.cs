using System.Text.Json;
using StackDuel.Server.Features.Problems.Contracts;
using StackDuel.Server.Features.Problems.Domain.Enums;
using StackDuel.Server.Features.Problems.Domain.ValueObjects;
using StackDuel.Server.Features.Problems.Generation;

namespace StackDuel.Server.Tests.Features.Problems.Generation;

public sealed class ConstraintCheckerTests
{
    private static readonly InputSpecification Function = new(
        TestType.Function,
        [
            new("nums", "integer[]"),
            new("k", "integer"),
            new("grid", "integer[][]"),
            new("word", "string"),
            new("root", "TreeNode?"),
            new("team", "Employee?"),
        ],
        [],
        [
            new CustomType(
                "TreeNode",
                ValueEncoding.BinaryTree,
                [new("val", "integer"), new("left", "TreeNode?"), new("right", "TreeNode?")],
                []
            ),
            new CustomType(
                "Employee",
                ValueEncoding.Properties,
                [new("salary", "decimal"), new("reports", "Employee[]")],
                []
            ),
        ],
        [
            Range("length", "nums", 1, 5),
            Range("value", "nums[i]", 1, 9),
            new("order", "nums", null, null, null, null, Direction: "ascending"),
            new("unique", "nums", null, null, null, null),
            new("value", "k", 1, null, null, null, MaximumSubject: "nums.length"),
            Range("length", "grid", 1, 3),
            Range("length", "grid[i]", 1, 3),
            new("same_lengths", "grid", null, null, null, null),
            new("choices", "grid[i][j]", null, null, null, null, Choices: "[0, 1]"),
            Range("length", "word", 1, 3),
            new("characters", "word", null, null, "lowercase_letters", null),
            Range("nodes", "root", 0, 5),
            Range("value", "TreeNode.val", 1, 9),
            new("search_tree", "root", null, null, null, null),
            Range("value", "Employee.salary", 0.5m, 9),
            Range("length", "Employee.reports", 0, 2),
            new("depth", "Employee", null, 2, null, null),
        ]
    );

    private static readonly InputSpecification Class = new(
        TestType.Class,
        [new("capacity", "integer")],
        [new MethodSignature("put", [new("key", "integer")], "void")],
        [],
        [
            Range("value", "capacity", 1, 5),
            new("value", "key", 0, null, null, null, MaximumSubject: "capacity"),
            Range("calls", null, 1, 2),
        ]
    );

    [Fact]
    public void AcceptsEverythingTheRulesGenerate()
    {
        foreach (InputSpecification specification in new[] { Function, Class })
            for (int index = 0; index < 300; index++)
            {
                string input = InputGenerator.Generate(specification, 5, index).ToJsonString();

                Assert.Null(ConstraintChecker.FindProblem(specification, JsonElement.Parse(input)));
            }
    }

    [Theory]
    [InlineData("""[[], 1, [[0]], "a", [], null]""", "`1 <= nums.length <= 5`")]
    [InlineData("""[[12], 1, [[0]], "a", [], null]""", "`1 <= nums[i] <= 9`")]
    [InlineData("""[[2, 1], 1, [[0]], "a", [], null]""", "ascending")]
    [InlineData("""[[2, 2], 1, [[0]], "a", [], null]""", "unique")]
    [InlineData("""[[1], 2, [[0]], "a", [], null]""", "`1 <= k <= nums.length`")]
    [InlineData("""[[1], 1, [[0], [0, 1]], "a", [], null]""", "same length")]
    [InlineData("""[[1], 1, [[2]], "a", [], null]""", "`0` or `1`")]
    [InlineData("""[[1], 1, [[0]], "A", [], null]""", "lowercase")]
    [InlineData("""[[1], 1, [[0]], "a", [5, 6], null]""", "search tree")]
    [InlineData("""[[1], 1, [[0]], "a", [5, 3, null, null, 6], null]""", "search tree")]
    [InlineData("""[[1], 1, [[0]], "a", [], {"salary": 0.1, "reports": []}]""", "`0.5 <= Employee.salary <= 9`")]
    [InlineData(
        """[[1], 1, [[0]], "a", [], {"salary":1,"reports":[{"salary":1,"reports":[{"salary":1,"reports":[]}]}]}]""",
        "2 levels deep"
    )]
    [InlineData("""[[1.5], 1, [[0]], "a", [], null]""", "must be of type integer")]
    [InlineData("""[[1], 1]""", "6 inputs are needed")]
    [InlineData("""[1, 1, [[0]], "a", [], null]""", "shape")]
    public void SaysWhatIsWrong(string input, string expected) =>
        Assert.Contains(
            expected,
            ConstraintChecker.FindProblem(Function, JsonElement.Parse(input)),
            StringComparison.Ordinal
        );

    [Theory]
    [InlineData("""{"arguments": [9], "calls": [{"method": "put", "arguments": [1]}]}""", "`1 <= capacity <= 5`")]
    [InlineData("""{"arguments": [2], "calls": [{"method": "put", "arguments": [3]}]}""", "`0 <= key <= capacity`")]
    [InlineData("""{"arguments": [2], "calls": []}""", "between 1 and 2 calls")]
    [InlineData("""{"arguments": [2], "calls": [{"method": "drop", "arguments": []}]}""", "no method called 'drop'")]
    public void SaysWhatIsWrongWithCalls(string input, string expected) =>
        Assert.Contains(
            expected,
            ConstraintChecker.FindProblem(Class, JsonElement.Parse(input)),
            StringComparison.Ordinal
        );

    private static ProblemConstraint Range(string kind, string? subject, decimal minimum, decimal maximum) =>
        new(kind, subject, minimum, maximum, null, null);
}
