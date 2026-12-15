using SLib23T1080033.Models.Constant;
using SLib23T1080033.Models.Entities;

namespace SLib23T1080033.Models.DTOs;

/// <summary>
/// DTO mở rộng từ <see cref="Loan"/> phục vụ hiển thị danh sách, chi tiết và in phiếu mượn.
/// </summary>
public class LoanDTO : Loan
{
    public string MemberCode { get; set; } = string.Empty;
    public string MemberFullName { get; set; } = string.Empty;
    public string MemberTypeName { get; set; } = string.Empty;
    public string? MemberPhone { get; set; }
    public string? MemberEmail { get; set; }
    public string MemberStatus { get; set; } = string.Empty;
    public string? EmployeeName { get; set; }

    public int TotalItems { get; set; }
    public int BorrowedItemsCount { get; set; }
    public int ReturnedItemsCount { get; set; }
    public int LostItemsCount { get; set; }
    public int OverdueItemsCount { get; set; }

    /// <summary>Hạn trả gần nhất trong các bản sao chưa trả (nếu có).</summary>
    public DateTime? NearestDueAt { get; set; }

    public bool HasOverdueItems => OverdueItemsCount > 0;
    public bool IsActive => LoanStatus == DatabaseConstant.LOANS_LOANSTATUS_ACTIVE;
}
