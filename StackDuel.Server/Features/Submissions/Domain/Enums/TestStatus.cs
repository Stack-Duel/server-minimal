using System.Text.Json.Serialization;

namespace StackDuel.Server.Features.Submissions.Domain.Enums;

[JsonConverter(typeof(JsonStringEnumConverter<TestStatus>))]
public enum TestStatus
{
    Accepted,
    WrongAnswer,
    CompileError,
    RuntimeError,
    TimeLimitExceeded,
}
