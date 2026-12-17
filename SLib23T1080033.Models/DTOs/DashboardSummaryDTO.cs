namespace SLib23T1080033.Models.DTOs;

/// <summary>
/// Số liệu tổng quan lưu thông và kho sách hiển thị trên Trang chủ (Dashboard).
/// </summary>
public class DashboardSummaryDTO
{
    public int TotalActiveBooks { get; init; }
    public int TotalCopies { get; init; }
    public int AvailableCopies { get; init; }
    public int TotalActiveMembers { get; init; }

    public int ActiveLoansCount { get; init; }
    public int PendingRequestsCount { get; init; }
    public int BorrowedItemsCount { get; init; }
    public int OverdueItemsCount { get; init; }
    public int ReturnedTodayCount { get; init; }
    public int BorrowedTodayCount { get; init; }

    /// <summary>Danh sách các bản sao quá hạn hoặc sắp đến hạn trả (tối đa 6 dòng gần nhất).</summary>
    public IReadOnlyList<LoanItemDTO> UrgentItems { get; init; } = [];
}
