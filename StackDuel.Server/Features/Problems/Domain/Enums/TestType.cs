using System.Text.Json.Serialization;

namespace StackDuel.Server.Features.Problems.Domain.Enums;

[JsonConverter(typeof(JsonStringEnumConverter<TestType>))]
public enum TestType
{
    Function,
    Class,
    Stdio,
}
