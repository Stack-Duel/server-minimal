namespace StackDuel.Server.Platform.Pagination;

public sealed record PageResult<T>(IReadOnlyList<T> Results, int Total, int Page, int Size)
{
    public int TotalPages => Size > 0 && Total > 0 ? (int)Math.Ceiling((double)Total / Size) : 0;

    public bool HasPrevious => Page > MinimumPage;

    public bool HasNext => Page < TotalPages;

    private const int MinimumPage = 1;
}
