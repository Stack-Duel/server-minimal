using StackDuel.Server.Features.Problems.Domain.Enums;
using StackDuel.Server.Features.Problems.Domain.Exceptions;

namespace StackDuel.Server.Features.Problems.Domain.ValueObjects;

public sealed record Difficulty
{
    public Difficulty(int value)
    {
        if (value < MinValue)
            throw new InvalidDifficultyException($"Difficulty cannot be less than {MinValue}.");

        if (value > MaxValue)
            throw new InvalidDifficultyException($"Difficulty cannot exceed {MaxValue}.");

        Value = value;
    }

    public override string ToString() => $"{Value} ({Tier})";

    public const int BeginnerMin = 0;
    public const int BeginnerMax = 200;
    public const int EasyMin = 201;
    public const int EasyMax = 500;
    public const int IntermediateMin = 501;
    public const int IntermediateMax = 1000;
    public const int AdvancedMin = 1001;
    public const int AdvancedMax = 2000;
    public const int ExpertMin = 2001;
    public const int MinValue = 0;

    public const int MaxValue = 4000;

    public DifficultyTier Tier =>
        Value switch
        {
            <= 200 => DifficultyTier.Beginner,
            <= 500 => DifficultyTier.Easy,
            <= 1000 => DifficultyTier.Intermediate,
            <= 2000 => DifficultyTier.Advanced,
            _ => DifficultyTier.Expert,
        };

    public int Value { get; }
}
