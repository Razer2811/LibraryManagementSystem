namespace SLib23T1080033.Models.DTOs;

/// <summary>
/// Kết quả phân trang và thống kê tổng quan cho danh sách phiếu tạm.
/// </summary>
public class LoanRequestPageDTO
{
    public IReadOnlyList<LoanRequestDTO> Items { get; set; } = [];
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 10;
    public int TotalCount { get; set; }
    public int TotalPages => PageSize <= 0 ? 0 : (int)Math.Ceiling((double)TotalCount / PageSize);

    public int AllCount { get; set; }
    public int PendingCount { get; set; }
    public int ConvertedCount { get; set; }
    public int CancelledCount { get; set; }
}
