using System.Text.Json;
using System.Text.Json.Nodes;
using StackDuel.Server.Features.Problems.Contracts;
using StackDuel.Server.Features.Problems.Domain.Enums;
using StackDuel.Server.Features.Problems.Domain.ValueObjects;
using StackDuel.Server.Features.Problems.ProvidedCode;

namespace StackDuel.Server.Features.Problems.Generation;

internal sealed class ValueGenerator(InputSpecification specification, SeededRandom random)
{
    private const string Lowercase = "abcdefghijklmnopqrstuvwxyz";
    private const string Letters = $"{Lowercase}ABCDEFGHIJKLMNOPQRSTUVWXYZ";
    private const string Digits = "0123456789";
    private const int DecimalScale = 100;
    private const int NullOdds = 5;
    private const int AttemptsPerUniqueValue = 200;

    private readonly ConstraintSet _constraints = new(specification.Constraints);
    private readonly Dictionary<string, CustomType> _types = specification.Types.ToDictionary(
        type => type.Name,
        StringComparer.Ordinal
    );
    private readonly Dictionary<string, int> _depths = new(StringComparer.Ordinal);

    public long CallCount() => Count("calls", null);

    public Dictionary<string, JsonNode?> Arguments(IReadOnlyList<TypedName> parameters, string? method = null)
    {
        _constraints.Method = method;
        Dictionary<string, JsonNode?> values = new(StringComparer.Ordinal);

        foreach (TypedName parameter in parameters)
            _constraints.Forget(parameter.Name);

        List<TypedName> waiting = [.. parameters];

        while (waiting.Count > 0)
        {
            TypedName next = waiting.Find(parameter =>
                !_constraints
                    .Dependencies(parameter.Name)
                    .Any(dependency => waiting.Exists(other => other.Name == dependency))
            )
                ?? throw new InputGenerationException(
                    $"These inputs limit each other: {string.Join(", ", waiting.Select(item => item.Name))}."
                );

            values[next.Name] = Value(TypeExpression.Parse(next.Type), next.Name);
            waiting.Remove(next);
        }

        return values;
    }

    private JsonNode? Value(TypeExpression type, string subject, bool isNullable = false) =>
        type switch
        {
            TypeExpression.Nullable(TypeExpression.Custom custom) when !IsObject(custom) => Custom(
                custom,
                subject,
                isNullable: true
            ),
            TypeExpression.Nullable nullable => IsTooDeep(nullable) || random.Between(1, NullOdds) == 1
                ? null
                : Value(nullable.Value, subject),
            TypeExpression.ListOf list => List(list, subject),
            TypeExpression.Custom custom => Custom(custom, subject, isNullable),
            TypeExpression.Primitive primitive => Scalar(primitive, subject),
            _ => throw new InputGenerationException($"'{subject}' has a type that cannot be generated."),
        };

    private JsonValue Scalar(TypeExpression.Primitive type, string subject)
    {
        if (_constraints.Find("choices", subject) is { } choices)
        {
            JsonArray options = Choices(choices);
            JsonValue choice = options[random.Index(options.Count)]!.DeepClone().AsValue();

            if (choice.GetValueKind() == JsonValueKind.Number)
                _constraints.Remember(subject, choice.GetValue<decimal>());

            return choice;
        }

        switch (type.Name)
        {
            case "integer":
            {
                (long minimum, long maximum) = IntegerRange(subject);
                long value = random.BetweenOrBoundary(minimum, maximum);
                _constraints.Remember(subject, value);
                return JsonValue.Create((decimal)value);
            }
            case "decimal":
            {
                (long minimum, long maximum) = Scaled(_constraints.Range("value", subject), DecimalScale, subject);
                decimal value = random.BetweenOrBoundary(minimum, maximum) / (decimal)DecimalScale;
                _constraints.Remember(subject, value);
                return JsonValue.Create(value);
            }
            case "boolean":
                return JsonValue.Create(random.Between(0, 1) == 1);
            case "string":
                return Text(subject);
            default:
                throw new InputGenerationException($"'{subject}' is {type.Name}, which has no values.");
        }
    }

    private JsonValue Text(string subject)
    {
        long length = Length(subject);
        string characters = Characters(subject);

        return JsonValue.Create(
            string.Concat(Enumerable.Range(0, (int)length).Select(_ => characters[random.Index(characters.Length)]))
        );
    }

    private JsonArray List(TypeExpression.ListOf type, string subject)
    {
        if (IsTooDeep(type))
        {
            return _constraints.Range("length", subject).Minimum == 0
                ? []
                : throw new InputGenerationException($"'{subject}' cannot be empty, so its nesting never ends.");
        }

        string item = Item(subject);
        bool isUnique = _constraints.Has("unique", subject);
        long length = Length(subject, isUnique ? Capacity(type.Item, item) : null);

        if (_constraints.Has("same_lengths", subject))
        {
            if (type.Item is not TypeExpression.ListOf)
                throw new InputGenerationException($"'{subject}' needs rows to give them the same length.");

            _constraints.Remember($"{item}.same", Length(item));
        }

        return new JsonArray([.. Ordered(Items(type.Item, item, length, isUnique), subject)]);
    }

    private JsonNode Custom(TypeExpression.Custom type, string subject, bool isNullable)
    {
        CustomType definition = Definition(type.Name);

        if (definition.Encoding == ValueEncoding.Properties)
            return Object(definition);

        if (definition.Encoding == ValueEncoding.Graph)
            throw new InputGenerationException($"'{subject}' is a graph, which cannot be generated yet.");

        TypedName field = definition.Fields.Single(candidate => candidate.Type.TrimEnd('?') != definition.Name);
        string item = $"{definition.Name}.{field.Name}";
        TypeExpression itemType = TypeExpression.Parse(field.Type);
        bool isSearchTree = _constraints.Has("search_tree", subject);
        bool isUnique = isSearchTree || _constraints.Has("unique", subject);
        long count = Count("nodes", subject, isUnique ? Capacity(itemType, item) : null);

        if (count == 0 && !isNullable)
            throw new InputGenerationException($"'{subject}' needs at least one node.");

        _constraints.Remember($"{subject}.length", count);
        List<JsonNode?> values = Items(itemType, item, count, isUnique);

        if (definition.Encoding == ValueEncoding.LinkedList)
        {
            return isSearchTree
                ? throw new InputGenerationException($"'{subject}' is a list, so it cannot be a search tree.")
                : new JsonArray([.. Ordered(values, subject)]);
        }

        if (_constraints.Has("order", subject))
            throw new InputGenerationException($"'{subject}' is a tree, so it cannot be sorted.");

        return Tree(isSearchTree ? Sorted(values, subject) : values, isSearchTree);
    }

    private JsonObject Object(CustomType type)
    {
        int depth = _depths.GetValueOrDefault(type.Name) + 1;

        if (depth > 1 && !_constraints.Has("depth", type.Name))
            throw new InputGenerationException($"Add a 'depth' constraint for '{type.Name}', which contains itself.");

        if (_constraints.Find("depth", type.Name) is { } limit && depth > limit.Maximum)
            throw new InputGenerationException($"'{type.Name}' always contains itself, so its nesting never ends.");

        _depths[type.Name] = depth;
        JsonObject value = [];

        foreach (TypedName field in type.Fields)
            value[field.Name] = Value(TypeExpression.Parse(field.Type), $"{type.Name}.{field.Name}");

        _depths[type.Name] = depth - 1;

        return value;
    }

    private JsonArray Tree(List<JsonNode?> values, bool isInOrder)
    {
        List<int[]> children = [];
        List<(int Parent, int Side)> free = [];

        for (int node = 0; node < values.Count; node++)
        {
            if (node > 0)
            {
                int slot = random.Index(free.Count);
                (int parent, int side) = free[slot];
                children[parent][side] = node;
                free[slot] = free[^1];
                free.RemoveAt(free.Count - 1);
            }

            children.Add([-1, -1]);
            free.Add((node, 0));
            free.Add((node, 1));
        }

        int[] order = isInOrder ? InOrder(children) : [.. Enumerable.Range(0, values.Count)];
        List<JsonNode?> written = [];
        Queue<int> queue = new();

        if (values.Count > 0)
            queue.Enqueue(0);

        int remaining = values.Count;

        while (remaining > 0)
        {
            int node = queue.Dequeue();

            if (node < 0)
            {
                written.Add(null);
                continue;
            }

            written.Add(values[order[node]]);
            remaining--;
            queue.Enqueue(children[node][0]);
            queue.Enqueue(children[node][1]);
        }

        return new JsonArray([.. written]);
    }

    private static int[] InOrder(List<int[]> children)
    {
        int[] positions = new int[children.Count];
        Stack<int> parents = new();
        int node = children.Count > 0 ? 0 : -1;
        int position = 0;

        while (node >= 0 || parents.Count > 0)
        {
            while (node >= 0)
            {
                parents.Push(node);
                node = children[node][0];
            }

            node = parents.Pop();
            positions[node] = position++;
            node = children[node][1];
        }

        return positions;
    }

    private List<JsonNode?> Items(TypeExpression type, string subject, long count, bool isUnique)
    {
        List<JsonNode?> items = [];
        HashSet<string> seen = new(StringComparer.Ordinal);
        long attempts = count * AttemptsPerUniqueValue;

        while (items.Count < count)
        {
            JsonNode? item = Value(type, subject);

            if (!isUnique || seen.Add(item?.ToJsonString() ?? "null"))
                items.Add(item);
            else if (--attempts <= 0)
                throw new InputGenerationException($"There are not enough different values for '{subject}'.");
        }

        return items;
    }

    private List<JsonNode?> Ordered(List<JsonNode?> values, string subject)
    {
        if (_constraints.Find("order", subject) is not { } order)
            return values;

        List<JsonNode?> sorted = Sorted(values, subject);

        if (order.Direction == "descending")
            sorted.Reverse();

        return sorted;
    }

    private static List<JsonNode?> Sorted(List<JsonNode?> values, string subject)
    {
        if (values.TrueForAll(value => value?.GetValueKind() == JsonValueKind.Number))
            return [.. values.OrderBy(value => value!.GetValue<decimal>())];

        if (values.TrueForAll(value => value?.GetValueKind() == JsonValueKind.String))
            return [.. values.OrderBy(value => value!.GetValue<string>(), StringComparer.Ordinal)];

        throw new InputGenerationException($"Only numbers and text can be sorted, and '{subject}' holds neither.");
    }

    private long Length(string subject, long? capacity = null)
    {
        long length = _constraints.Recall($"{subject}.same") is { } same
            ? (long)same
            : Count("length", subject, capacity);
        _constraints.Remember($"{subject}.length", length);

        return length;
    }

    private long Count(string kind, string? subject, long? capacity = null)
    {
        (long minimum, long maximum) = Scaled(_constraints.Range(kind, subject), 1, subject);
        maximum = Math.Min(maximum, capacity ?? maximum);

        return minimum <= maximum
            ? random.BetweenOrBoundary(minimum, maximum)
            : throw new InputGenerationException($"There are not enough different values to fill '{subject}'.");
    }

    private long? Capacity(TypeExpression type, string subject)
    {
        if (_constraints.Find("choices", subject) is { } choices)
            return Choices(choices).Count;

        if (type is not TypeExpression.Primitive { Name: "integer" or "boolean" } primitive)
            return null;

        if (primitive.Name == "boolean")
            return 2;

        (long minimum, long maximum) = IntegerRange(subject);

        return maximum - minimum + 1;
    }

    private (long Minimum, long Maximum) IntegerRange(string subject)
    {
        (decimal minimum, decimal maximum) = _constraints.Range("value", subject);

        return minimum < int.MinValue || maximum > int.MaxValue
            ? throw new InputGenerationException($"'{subject}' is an integer, so it has to fit in 32 bits.")
            : Scaled((minimum, maximum), 1, subject);
    }

    private static (long Minimum, long Maximum) Scaled(
        (decimal Minimum, decimal Maximum) range,
        int scale,
        string? subject
    )
    {
        decimal minimum = Math.Ceiling(range.Minimum * scale);
        decimal maximum = Math.Floor(range.Maximum * scale);

        return minimum <= maximum && minimum >= long.MinValue && maximum <= long.MaxValue
            ? ((long)minimum, (long)maximum)
            : throw new InputGenerationException($"No value fits the limits of '{subject}'.");
    }

    private string Characters(string subject) =>
        _constraints.Require("characters", subject).Characters switch
        {
            "lowercase_letters" => Lowercase,
            "letters" => Letters,
            "digits" => Digits,
            "letters_and_digits" => $"{Letters}{Digits}",
            "letters_and_spaces" => $"{Letters} ",
            var characters => throw new InputGenerationException($"'{characters}' is not a set of characters."),
        };

    private bool IsObject(TypeExpression.Custom type) => Definition(type.Name).Encoding == ValueEncoding.Properties;

    private bool IsTooDeep(TypeExpression type) =>
        type switch
        {
            TypeExpression.ListOf list => IsTooDeep(list.Item),
            TypeExpression.Nullable nullable => IsTooDeep(nullable.Value),
            TypeExpression.Custom custom => _constraints.Find("depth", custom.Name) is { } limit
                && _depths.GetValueOrDefault(custom.Name) >= limit.Maximum,
            _ => false,
        };

    private CustomType Definition(string name) =>
        _types.GetValueOrDefault(name) ?? throw new InputGenerationException($"The type '{name}' is not known.");

    private static JsonArray Choices(ProblemConstraint constraint) => JsonNode.Parse(constraint.Choices!)!.AsArray();

    private static string Item(string subject) => $"{subject}[{(char)('i' + subject.Count(letter => letter == '['))}]";
}
