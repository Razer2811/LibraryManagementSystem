using SLib23T1080033.Models.Constant;

namespace SLib23T1080033.Models.DTOs;

/// <summary>
/// Thông tin bạn đọc kèm hạn mức mượn hiện tại phục vụ Form 1 (Tìm kiếm bạn đọc) khi lập phiếu mượn.
/// </summary>
public class MemberBorrowLookupDTO
{
    public int MemberId { get; set; }
    public string MemberCode { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public string? Organization { get; set; }
    public string MemberStatus { get; set; } = string.Empty;
    public DateTime? ExpiredAt { get; set; }

    public int MemberTypeId { get; set; }
    public string MemberTypeName { get; set; } = string.Empty;
    public int MaxActiveLoans { get; set; }
    public int LoanPeriodDays { get; set; }
    public int MaxRenewals { get; set; }

    /// <summary>Số bản sao sách bạn đọc hiện đang mượn chưa trả.</summary>
    public int CurrentBorrowedCount { get; set; }

    /// <summary>Số bản sao đang mượn đã quá hạn.</summary>
    public int OverdueCount { get; set; }

    /// <summary>Danh sách BookId mà độc giả hiện đang mượn (để chặn mượn trùng cùng đầu sách).</summary>
    public IReadOnlyList<int> ActiveBorrowedBookIds { get; set; } = [];

    public int RemainingQuota => Math.Max(0, MaxActiveLoans - CurrentBorrowedCount);

    public bool IsCardExpired => ExpiredAt.HasValue && ExpiredAt.Value.Date < DateTime.Today;

    public bool CanBorrow =>
        MemberStatus == DatabaseConstant.MEMBERS_MEMBERSTATUS_ACTIVE
        && !IsCardExpired
        && OverdueCount == 0
        && RemainingQuota > 0;

    public string? BlockReason
    {
        get
        {
            if (MemberStatus != DatabaseConstant.MEMBERS_MEMBERSTATUS_ACTIVE)
                return $"Thẻ độc giả hiện đang ở trạng thái '{MemberStatus}', không thể mượn sách.";
            if (IsCardExpired)
                return $"Thẻ độc giả đã hết hạn vào ngày {ExpiredAt:dd/MM/yyyy}.";
            if (OverdueCount > 0)
                return $"Độc giả đang có {OverdueCount} cuốn sách quá hạn chưa trả. Vui lòng hoàn trả sách quá hạn trước khi mượn thêm.";
            if (RemainingQuota <= 0)
                return $"Độc giả đã mượn đạt hạn mức tối đa ({CurrentBorrowedCount}/{MaxActiveLoans} cuốn).";
            return null;
        }
    }
}
