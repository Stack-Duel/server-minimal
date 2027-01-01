using StackDuel.Server.Features.Problems.Contracts;
using StackDuel.Server.Features.Problems.Domain.Enums;
using StackDuel.Server.Features.Problems.ProvidedCode;

namespace StackDuel.Server.Tests.Features.Problems.ProvidedCode;

public sealed class ProvidedCodeWriterTests
{
    private static readonly CustomType Node = new(
        "Node",
        ValueEncoding.Graph,
        [
            new TypedName("tags", "string?[]"),
            new TypedName("weight", "decimal?"),
            new TypedName("links", "Node[]"),
            new TypedName("next", "Node?"),
        ],
        []
    );

    [Theory]
    [InlineData(
        "javascript",
        """
        class Node {
          constructor(tags, weight, links, next = null) {
            this.tags = tags;
            this.weight = weight;
            this.links = links;
            this.next = next;
          }
        }

        """
    )]
    [InlineData(
        "python",
        """
        class Node:
            def __init__(self, tags: list[str | None], weight: float | None, links: "list[Node]", next: "Node | None" = None):
                self.tags = tags
                self.weight = weight
                self.links = links
                self.next = next

        """
    )]
    [InlineData(
        "java",
        """
        class Node {
            String[] tags;
            Double weight;
            Node[] links;
            Node next;

            Node(String[] tags, Double weight, Node[] links, Node next) {
                this.tags = tags;
                this.weight = weight;
                this.links = links;
                this.next = next;
            }
        }

        """
    )]
    [InlineData(
        "cpp",
        """
        struct Node {
            std::vector<std::optional<std::string>> tags;
            std::optional<double> weight;
            std::vector<Node*> links;
            Node* next;

            Node(std::vector<std::optional<std::string>> tags, std::optional<double> weight, std::vector<Node*> links, Node* next = {})
                : tags(tags), weight(weight), links(links), next(next) {}
        };

        """
    )]
    public void WritesTheClassInEachLanguage(string language, string expected) =>
        Assert.Equal(expected, ProvidedCodeWriter.Write(language, [Node]));

    [Theory]
    [InlineData("python", "integer", "x: int)")]
    [InlineData("python", "boolean", "x: bool)")]
    [InlineData("java", "integer?", "Integer x;")]
    [InlineData("java", "boolean?", "Boolean x;")]
    [InlineData("java", "integer[][]", "int[][] x;")]
    [InlineData("java", "string?", "String x;")]
    [InlineData("java", "decimal", "double x;")]
    [InlineData("java", "boolean", "boolean x;")]
    [InlineData("cpp", "integer", "int x;")]
    [InlineData("cpp", "boolean", "bool x;")]
    [InlineData("cpp", "Node", "Node* x;")]
    public void MapsFieldTypes(string language, string type, string expected)
    {
        CustomType box = new("Box", ValueEncoding.Properties, [new TypedName("x", type)], []);

        Assert.Contains(expected, ProvidedCodeWriter.Write(language, [box]), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("javascript", "\n  addReport(newReport, atIndex) { ... }\n}\n")]
    [InlineData("python", "\n    def add_report(self, new_report: \"Employee\", at_index: int | None) -> None: ...\n")]
    [InlineData("java", "\n    void addReport(Employee newReport, Integer atIndex);\n}\n")]
    [InlineData("cpp", "\n    void addReport(Employee* newReport, std::optional<int> atIndex);\n};\n")]
    public void ShowsMethodsWithoutTheirBodies(string language, string expected)
    {
        CustomType employee = new(
            "Employee",
            ValueEncoding.Properties,
            [new TypedName("fullName", "string")],
            [
                new MethodSignature(
                    "addReport",
                    [new TypedName("newReport", "Employee"), new TypedName("atIndex", "integer?")],
                    "void"
                ),
            ]
        );

        Assert.EndsWith(expected, ProvidedCodeWriter.Write(language, [employee]), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("python", "class Marker:\n    def __init__(self):\n        pass\n")]
    [InlineData("cpp", "struct Marker {\n\n    Marker() {}\n};\n")]
    [InlineData("java", "class Marker {\n\n    Marker() {\n    }\n}\n")]
    [InlineData("javascript", "class Marker {\n  constructor() {\n  }\n}\n")]
    public void WritesValidClassesWithoutFields(string language, string expected) =>
        Assert.Equal(
            expected,
            ProvidedCodeWriter.Write(language, [new CustomType("Marker", ValueEncoding.Properties, [], [])])
        );

    [Theory]
    [InlineData("name", "name")]
    [InlineData("fullName", "full_name")]
    [InlineData("parseURL", "parse_url")]
    [InlineData("nodeID", "node_id")]
    [InlineData("URLParser", "url_parser")]
    [InlineData("parseHTTPResponse", "parse_http_response")]
    [InlineData("getX", "get_x")]
    [InlineData("level2Boss", "level2_boss")]
    [InlineData("already_snake", "already_snake")]
    public void NamesPythonFieldsInSnakeCase(string name, string expected)
    {
        CustomType employee = new("Employee", ValueEncoding.Properties, [new TypedName(name, "string")], []);

        Assert.Contains(
            $"self.{expected} = {expected}\n",
            ProvidedCodeWriter.Write("python", [employee]),
            StringComparison.Ordinal
        );
    }

    [Fact]
    public void DeclaresCppTypesFirst_SoTheyCanReferToEachOther()
    {
        CustomType tree = new("Tree", ValueEncoding.Properties, [new TypedName("root", "Node")], []);

        Assert.StartsWith(
            "struct Tree;\nstruct Node;\n\nstruct Tree {",
            ProvidedCodeWriter.Write("cpp", [tree, Node]),
            StringComparison.Ordinal
        );
    }

    [Theory]
    [InlineData("python", 0)]
    [InlineData("brainfuck", 1)]
    public void WritesNothing_WithoutTypesOrForAnUnknownLanguage(string language, int count) =>
        Assert.Null(ProvidedCodeWriter.Write(language, [.. Enumerable.Repeat(Node, count)]));
}
