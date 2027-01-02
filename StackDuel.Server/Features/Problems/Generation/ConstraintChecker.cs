using System.Text.Json;
using StackDuel.Server.Features.Problems.Contracts;
using StackDuel.Server.Features.Problems.Domain.Enums;
using StackDuel.Server.Features.Problems.Domain.ValueObjects;
using StackDuel.Server.Features.Problems.ProvidedCode;

namespace StackDuel.Server.Features.Problems.Generation;

internal sealed class ConstraintChecker
{
    private readonly ConstraintSet _constraints;
    private readonly Dictionary<string, CustomType> _types;
    private readonly Dictionary<string, int> _depths = new(StringComparer.Ordinal);

    private ConstraintChecker(InputSpecification specification)
    {
        _constraints = new ConstraintSet(specification.Constraints);
        _types = specification.Types.ToDictionary(type => type.Name, StringComparer.Ordinal);
    }

    public static string? FindProblem(InputSpecification specification, JsonElement values)
    {
        try
        {
            return new ConstraintChecker(specification).Problems(specification, values).FirstOrDefault();
        }
        catch (Exception exception) when (exception is InvalidOperationException or KeyNotFoundException)
        {
            return "The input does not have the shape the problem expects.";
        }
    }

    private IEnumerable<string> Problems(InputSpecification specification, JsonElement values)
    {
        if (specification.TestType != TestType.Class)
            return Arguments(specification.Parameters, values, null);

        JsonElement calls = values.GetProperty("calls");

        return Arguments(specification.Parameters, values.GetProperty("arguments"), null)
            .Concat(Within("calls", null, calls.GetArrayLength()))
            .Concat(
                calls
                    .EnumerateArray()
                    .SelectMany(call =>
                    {
                        string name = call.GetProperty("method").GetString()!;
                        MethodSignature? method = specification.Methods.FirstOrDefault(item => item.Name == name);

                        return method is null
                            ? [$"There is no method called '{name}'."]
                            : Arguments(method.Parameters, call.GetProperty("arguments"), name);
                    })
            );
    }

    private IEnumerable<string> Arguments(IReadOnlyList<TypedName> parameters, JsonElement values, string? method)
    {
        _constraints.Method = method;

        if (values.GetArrayLength() != parameters.Count)
        {
            yield return $"{parameters.Count} inputs are needed, but there are {values.GetArrayLength()}.";
            yield break;
        }

        foreach ((TypedName parameter, JsonElement value) in parameters.Zip(values.EnumerateArray()))
        {
            _constraints.Forget(parameter.Name);

            if (value.ValueKind == JsonValueKind.Number)
                _constraints.Remember(parameter.Name, value.GetDecimal());
            else if (value.ValueKind == JsonValueKind.Array)
                _constraints.Remember($"{parameter.Name}.length", value.GetArrayLength());
            else if (value.ValueKind == JsonValueKind.String)
                _constraints.Remember($"{parameter.Name}.length", value.GetString()!.Length);
        }

        foreach ((TypedName parameter, JsonElement value) in parameters.Zip(values.EnumerateArray()))
        foreach (string problem in Value(TypeExpression.Parse(parameter.Type), value, parameter.Name))
            yield return problem;
    }

    private IEnumerable<string> Value(TypeExpression type, JsonElement value, string subject) =>
        type switch
        {
            TypeExpression.Nullable when value.ValueKind == JsonValueKind.Null => [],
            TypeExpression.Nullable nullable => Value(nullable.Value, value, subject),
            TypeExpression.ListOf list => List(list, value, subject),
            TypeExpression.Custom custom => Custom(_types[custom.Name], value, subject),
            TypeExpression.Primitive primitive => Scalar(primitive, value, subject),
            _ => [],
        };

    private IEnumerable<string> Scalar(TypeExpression.Primitive type, JsonElement value, string subject)
    {
        bool hasType = type.Name switch
        {
            "integer" => value.ValueKind == JsonValueKind.Number && value.GetDecimal() % 1 == 0,
            "decimal" => value.ValueKind == JsonValueKind.Number,
            "boolean" => value.ValueKind is JsonValueKind.True or JsonValueKind.False,
            _ => value.ValueKind == JsonValueKind.String,
        };

        if (!hasType)
            return [$"'{subject}' must be of type {type.Name}."];

        if (_constraints.Find("choices", subject) is { } choices)
        {
            return JsonElement
                .Parse(choices.Choices!)
                .EnumerateArray()
                .Any(choice => JsonElement.DeepEquals(choice, value))
                ? []
                : [Broken(subject, choices)];
        }

        if (value.ValueKind == JsonValueKind.Number)
            return Within("value", subject, value.GetDecimal());

        return value.ValueKind == JsonValueKind.String ? Text(value.GetString()!, subject) : [];
    }

    private IEnumerable<string> Text(string value, string subject)
    {
        foreach (string problem in Within("length", subject, value.Length))
            yield return problem;

        if (_constraints.Find("characters", subject) is { } characters)
        {
            string allowed = CharacterSets.Find(characters.Characters!);

            if (!value.All(allowed.Contains))
                yield return Broken(subject, characters);
        }
    }

    private IEnumerable<string> List(TypeExpression.ListOf type, JsonElement value, string subject)
    {
        JsonElement[] items = [.. value.EnumerateArray()];
        string item = $"{subject}[{(char)('i' + subject.Count(letter => letter == '['))}]";

        foreach (string problem in Within("length", subject, items.Length))
            yield return problem;

        if (
            _constraints.Find("same_lengths", subject) is { } sameLengths
            && items.Select(row => row.GetArrayLength()).Distinct().Count() > 1
        )
        {
            yield return Broken(subject, sameLengths);
        }

        foreach (string problem in Arrangement(items, subject))
            yield return problem;

        foreach (string problem in items.SelectMany(each => Value(type.Item, each, item)))
            yield return problem;
    }

    private IEnumerable<string> Custom(CustomType type, JsonElement value, string subject)
    {
        if (type.Encoding == ValueEncoding.Properties)
            return Object(type, value);

        return type.Encoding == ValueEncoding.Graph ? [] : Nodes(type, value, subject);
    }

    private IEnumerable<string> Nodes(CustomType type, JsonElement value, string subject)
    {
        TypedName field = type.Fields.Single(candidate => candidate.Type.TrimEnd('?') != type.Name);
        TypeExpression itemType = TypeExpression.Parse(field.Type);
        JsonElement[] items =
        [
            .. value
                .EnumerateArray()
                .Where(item => type.Encoding == ValueEncoding.LinkedList || item.ValueKind != JsonValueKind.Null),
        ];

        foreach (string problem in Within("nodes", subject, items.Length))
            yield return problem;

        foreach (string problem in items.SelectMany(item => Value(itemType, item, $"{type.Name}.{field.Name}")))
            yield return problem;

        foreach (string problem in Arrangement(items, subject))
            yield return problem;

        if (_constraints.Find("search_tree", subject) is { } searchTree)
        {
            JsonElement[] inOrder = [.. InOrder([.. value.EnumerateArray()])];

            if (inOrder.Zip(inOrder.Skip(1)).Any(pair => Compare(pair.First, pair.Second) >= 0))
                yield return Broken(subject, searchTree);
        }
    }

    private IEnumerable<string> Object(CustomType type, JsonElement value)
    {
        int depth = _depths.GetValueOrDefault(type.Name) + 1;

        if (_constraints.Find("depth", type.Name) is { } limit && depth > limit.Maximum)
        {
            yield return Broken(type.Name, limit);
            yield break;
        }

        _depths[type.Name] = depth;

        foreach (TypedName field in type.Fields)
        {
            TypeExpression fieldType = TypeExpression.Parse(field.Type);

            foreach (string problem in Value(fieldType, value.GetProperty(field.Name), $"{type.Name}.{field.Name}"))
                yield return problem;
        }

        _depths[type.Name] = depth - 1;
    }

    private IEnumerable<string> Arrangement(JsonElement[] items, string subject)
    {
        if (
            _constraints.Find("unique", subject) is { } unique
            && items.Select(item => item.GetRawText()).Distinct().Count() < items.Length
        )
        {
            yield return Broken(subject, unique);
        }

        if (_constraints.Find("order", subject) is { } order)
        {
            int wrongSign = order.Direction == "descending" ? -1 : 1;

            if (items.Zip(items.Skip(1)).Any(pair => Math.Sign(Compare(pair.First, pair.Second)) == wrongSign))
                yield return Broken(subject, order);
        }
    }

    private IEnumerable<string> Within(string kind, string? subject, decimal value)
    {
        if (_constraints.Find(kind, subject) is not { } constraint)
            return [];

        decimal? minimum = constraint.Minimum ?? Recall(constraint.MinimumSubject);
        decimal? maximum = constraint.Maximum ?? Recall(constraint.MaximumSubject);

        return value < minimum || value > maximum ? [Broken(subject ?? "The input", constraint)] : [];
    }

    private decimal? Recall(string? subject) => subject is null ? null : _constraints.Recall(subject);

    private static string Broken(string subject, ProblemConstraint constraint) =>
        $"'{subject}' breaks a constraint: {constraint.Text}";

    private static int Compare(JsonElement first, JsonElement second) =>
        first.ValueKind == JsonValueKind.Number
            ? first.GetDecimal().CompareTo(second.GetDecimal())
            : string.CompareOrdinal(first.GetString(), second.GetString());

    private static List<JsonElement> InOrder(JsonElement[] nodes)
    {
        Dictionary<int, (int Left, int Right)> children = [];
        int next = 1;

        for (int index = 0; index < nodes.Length; index++)
        {
            if (nodes[index].ValueKind != JsonValueKind.Null)
                children[index] = (next++, next++);
        }

        List<JsonElement> visited = [];
        Stack<int> parents = new();
        int node = 0;

        while (children.ContainsKey(node) || parents.Count > 0)
        {
            while (children.TryGetValue(node, out var links))
            {
                parents.Push(node);
                node = links.Left;
            }

            node = parents.Pop();
            visited.Add(nodes[node]);
            node = children[node].Right;
        }

        return visited;
    }
}
