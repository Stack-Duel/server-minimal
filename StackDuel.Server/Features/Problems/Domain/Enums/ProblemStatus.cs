using System.Text.Json.Serialization;

namespace StackDuel.Server.Features.Problems.Domain.Enums;

[JsonConverter(typeof(JsonStringEnumConverter<ProblemStatus>))]
public enum ProblemStatus
{
    Draft = 1,
    Published = 2,
    Archived = 3,
    Pending = 4,
    Failed = 5,
}
