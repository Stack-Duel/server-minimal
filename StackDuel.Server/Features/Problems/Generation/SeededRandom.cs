namespace StackDuel.Server.Features.Problems.Generation;

internal sealed class SeededRandom(long seed, long index)
{
    private const ulong Increment = 0x9E3779B97F4A7C15;
    private const int BoundaryOdds = 10;

    private ulong _state = Mix(unchecked((ulong)seed + Increment)) ^ Mix(unchecked(((ulong)index + 1) * Increment));

    public long Between(long minimum, long maximum)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThan(minimum, maximum);

        ulong count = unchecked((ulong)maximum - (ulong)minimum + 1);

        if (count == 0)
            return unchecked((long)Next());

        ulong unusable = unchecked(0 - count) % count;
        ulong value = Next();

        while (value < unusable)
            value = Next();

        return unchecked((long)((ulong)minimum + (value % count)));
    }

    public long BetweenOrBoundary(long minimum, long maximum) =>
        Between(1, BoundaryOdds) switch
        {
            1 => minimum,
            2 => maximum,
            _ => Between(minimum, maximum),
        };

    public int Index(int count) => (int)Between(0, count - 1);

    private ulong Next()
    {
        _state = unchecked(_state + Increment);

        return Mix(_state);
    }

    private static ulong Mix(ulong value)
    {
        unchecked
        {
            value = (value ^ (value >> 30)) * 0xBF58476D1CE4E5B9;
            value = (value ^ (value >> 27)) * 0x94D049BB133111EB;

            return value ^ (value >> 31);
        }
    }
}
