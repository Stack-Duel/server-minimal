namespace StackDuel.Server.Platform.Pagination;

public sealed record PageRequest
{
    public const int MinPage = 1;

    public const int MinSize = 1;

    public const int MaxSize = 200;

    public const int DefaultSize = 20;

    public PageRequest(int? page = null, int? size = null, DateTime? timestamp = null)
    {
        Page = page is null ? MinPage : Math.Max(page.Value, MinPage);
        Size = size is null ? DefaultSize : Math.Clamp(size.Value, MinSize, MaxSize);
        Timestamp = timestamp is null ? DateTime.UtcNow : AsUtc(timestamp.Value);
    }

    public int Page { get; }

    public int Size { get; }

    public DateTime Timestamp { get; }

    public int Offset => (Page - 1) * Size;

    private static DateTime AsUtc(DateTime timestamp) =>
        timestamp.Kind switch
        {
            DateTimeKind.Utc => timestamp,
            DateTimeKind.Local => timestamp.ToUniversalTime(),
            _ => DateTime.SpecifyKind(timestamp, DateTimeKind.Utc),
        };
}
