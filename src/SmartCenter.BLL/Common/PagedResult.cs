namespace SmartCenter.BLL.Common;

public class PagedResult<T>
{
    public const int DefaultPageSize = 10;
    public const int MaxPageSize = 50;

    public IReadOnlyList<T> Items { get; init; } = Array.Empty<T>();
    public int PageNumber { get; init; } = 1;
    public int PageSize { get; init; } = DefaultPageSize;
    public int TotalCount { get; init; }
    public int TotalPages => Math.Max(1, (int)Math.Ceiling(TotalCount / (double)Math.Max(1, PageSize)));

    public static (int Page, int Size) Normalize(int pageNumber, int pageSize)
    {
        var normalizedPage = Math.Max(1, pageNumber);
        var normalizedSize = pageSize <= 0 ? DefaultPageSize : Math.Min(pageSize, MaxPageSize);
        return (normalizedPage, normalizedSize);
    }
}
