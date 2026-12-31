using System.Globalization;
using System.Text;
using StackDuel.Server.Features.Problems.ProvidedCode;

namespace StackDuel.Server.Features.Execution.Programs;

internal sealed class TypedCode(
    ProgramSource source,
    Func<TypedCode, TypeExpression, int, string> writeReader,
    Func<TypedCode, TypeExpression, int, string> writeWriter
)
{
    private readonly Dictionary<TypeExpression, int> _readers = [];
    private readonly Dictionary<TypeExpression, int> _writers = [];
    private readonly StringBuilder _functions = new();

    private readonly Dictionary<string, TypeShape> _shapes = source
        .Types.Select(type => TypeShape.From(type.Type))
        .ToDictionary(shape => shape.Name);

    public string Functions => _functions.ToString();

    public IEnumerable<(TypeExpression Type, int Number)> Readers => _readers.Select(pair => (pair.Key, pair.Value));

    public IEnumerable<(TypeExpression Type, int Number)> Writers => _writers.Select(pair => (pair.Key, pair.Value));

    public TypeShape Shape(string name) =>
        _shapes.GetValueOrDefault(name)
        ?? throw new UnsupportedProgramException($"The type {name} is not part of this problem.");

    public string Reader(string type) => Reader(TypeExpression.Parse(type));

    public string Writer(string type) => Writer(TypeExpression.Parse(type));

    public string Reader(TypeExpression type) => "read" + Number(_readers, Simplify(type), writeReader);

    public string Writer(TypeExpression type) => "write" + Number(_writers, Simplify(type), writeWriter);

    private static TypeExpression Simplify(TypeExpression type) =>
        type is TypeExpression.Nullable { Value: TypeExpression.Custom custom } ? custom : type;

    private string Number(
        Dictionary<TypeExpression, int> known,
        TypeExpression type,
        Func<TypedCode, TypeExpression, int, string> write
    )
    {
        if (!known.TryGetValue(type, out int number))
        {
            number = known.Count;
            known[type] = number;
            _functions.Append(write(this, type, number)).Append('\n');
        }

        return number.ToString(CultureInfo.InvariantCulture);
    }
}
