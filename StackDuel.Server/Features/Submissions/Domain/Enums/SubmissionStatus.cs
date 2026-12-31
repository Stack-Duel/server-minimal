using System.Text.Json.Serialization;

namespace StackDuel.Server.Features.Submissions.Domain.Enums;

[JsonConverter(typeof(JsonStringEnumConverter<SubmissionStatus>))]
public enum SubmissionStatus
{
    Queued,
    Running,
    Accepted,
    WrongAnswer,
    CompileError,
    RuntimeError,
    TimeLimitExceeded,
    Failed,
}
