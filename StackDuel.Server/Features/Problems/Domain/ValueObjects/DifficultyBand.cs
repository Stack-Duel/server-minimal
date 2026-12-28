using StackDuel.Server.Features.Problems.Domain.Enums;

namespace StackDuel.Server.Features.Problems.Domain.ValueObjects;

public static class DifficultyBand
{
    public static int MinimumFor(DifficultyTier tier) =>
        tier switch
        {
            DifficultyTier.Beginner => Difficulty.BeginnerMin,
            DifficultyTier.Easy => Difficulty.EasyMin,
            DifficultyTier.Intermediate => Difficulty.IntermediateMin,
            DifficultyTier.Advanced => Difficulty.AdvancedMin,
            DifficultyTier.Expert => Difficulty.ExpertMin,
            _ => Difficulty.MinValue,
        };

    public static int MaximumFor(DifficultyTier tier) =>
        tier switch
        {
            DifficultyTier.Beginner => Difficulty.BeginnerMax,
            DifficultyTier.Easy => Difficulty.EasyMax,
            DifficultyTier.Intermediate => Difficulty.IntermediateMax,
            DifficultyTier.Advanced => Difficulty.AdvancedMax,
            DifficultyTier.Expert => Difficulty.MaxValue,
            _ => Difficulty.MaxValue,
        };
}
