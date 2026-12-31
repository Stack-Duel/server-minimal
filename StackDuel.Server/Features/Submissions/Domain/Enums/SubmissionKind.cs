using System.Text.Json.Serialization;

namespace StackDuel.Server.Features.Submissions.Domain.Enums;

[JsonConverter(typeof(JsonStringEnumConverter<SubmissionKind>))]
public enum SubmissionKind
{
    Run,
    Submit,
}
