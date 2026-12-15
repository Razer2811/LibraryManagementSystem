namespace SLib23T1080033.Models.DTOs;

public class ReturnItemPageDTO
{
    public IReadOnlyList<LoanItemDTO> Items { get; init; } = [];
    public int Page { get; init; }
    public int PageSize { get; init; }
    public int TotalCount { get; init; }
    public int TotalPages => PageSize <= 0
        ? 0
        : (int)Math.Ceiling((double)TotalCount / PageSize);

    public int BorrowedCount { get; init; }
    public int OverdueCount { get; init; }
    public int ReturnedTodayCount { get; init; }
}
