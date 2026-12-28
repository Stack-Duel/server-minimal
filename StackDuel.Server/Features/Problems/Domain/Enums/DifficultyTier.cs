using System.Text.Json.Serialization;

namespace StackDuel.Server.Features.Problems.Domain.Enums;

[JsonConverter(typeof(JsonStringEnumConverter<DifficultyTier>))]
public enum DifficultyTier
{
    Beginner = 1,
    Easy = 2,
    Intermediate = 3,
    Advanced = 4,
    Expert = 5,
}
