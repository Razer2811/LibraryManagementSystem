using SLib23T1080033.Models.Constant;
using SLib23T1080033.Models.Entities;

namespace SLib23T1080033.Models.DTOs;

/// <summary>
/// DTO tổng hợp thông tin một phiếu tạm (dùng cho danh sách và tiêu đề trang chi tiết/in phiếu tạm).
/// </summary>
public class LoanRequestDTO : LoanRequest
{
    public string MemberCode { get; set; } = string.Empty;
    public string MemberFullName { get; set; } = string.Empty;
    public string MemberTypeName { get; set; } = string.Empty;
    public string? MemberPhone { get; set; }
    public string? MemberEmail { get; set; }
    public string MemberStatus { get; set; } = string.Empty;

    public string? EmployeeName { get; set; }
    public string? ConvertedByEmployeeName { get; set; }
    public string? ConvertedLoanCode { get; set; }

    public int TotalBooksCount { get; set; }
    public int FulfilledBooksCount { get; set; }
    public int SkippedBooksCount { get; set; }

    public bool IsPending => RequestStatus == DatabaseConstant.LOANREQUESTS_STATUS_PENDING;
    public bool IsConverted => RequestStatus == DatabaseConstant.LOANREQUESTS_STATUS_CONVERTED;
    public bool IsCancelled => RequestStatus == DatabaseConstant.LOANREQUESTS_STATUS_CANCELLED;
    public bool IsExpired => IsPending && ExpiresAt.HasValue && ExpiresAt.Value < DateTime.Now;
}
