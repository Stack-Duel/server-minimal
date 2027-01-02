using System.Text.Json.Nodes;
using StackDuel.Server.Features.Problems.Contracts;
using StackDuel.Server.Features.Problems.Domain.Enums;

namespace StackDuel.Server.Features.Problems.Generation;

internal static class InputGenerator
{
    public static JsonNode Generate(InputSpecification specification, long seed, int index)
    {
        SeededRandom random = new(seed, index);
        ValueGenerator values = new(specification, random);

        return specification.TestType switch
        {
            TestType.Function => ToArray(specification.Parameters, values.Arguments(specification.Parameters)),
            TestType.Class => Class(specification, values, random),
            TestType.Stdio => TextInput.Write(
                specification.TextTemplate
                    ?? throw new InputGenerationException("A problem that reads text needs a template for it."),
                values.Arguments(specification.Parameters)
            ),
            _ => throw new InputGenerationException($"{specification.TestType} problems cannot be generated."),
        };
    }

    private static JsonObject Class(InputSpecification specification, ValueGenerator values, SeededRandom random)
    {
        if (specification.Methods.Count == 0)
            throw new InputGenerationException("A class needs at least one method to call.");

        JsonArray arguments = ToArray(specification.Parameters, values.Arguments(specification.Parameters));
        JsonArray calls = [];
        long count = values.CallCount();

        for (long call = 0; call < count; call++)
        {
            MethodSignature method = specification.Methods[random.Index(specification.Methods.Count)];
            JsonObject written = new()
            {
                ["method"] = method.Name,
                ["arguments"] = ToArray(method.Parameters, values.Arguments(method.Parameters, method.Name)),
            };
            calls.Add((JsonNode)written);
        }

        return new JsonObject { ["arguments"] = arguments, ["calls"] = calls };
    }

    private static JsonArray ToArray(IReadOnlyList<TypedName> parameters, Dictionary<string, JsonNode?> values) =>
        new([.. parameters.Select(parameter => values[parameter.Name])]);
}
