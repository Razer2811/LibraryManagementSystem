using SLib23T1080033.Models.Constant;
using SLib23T1080033.Models.Entities;

namespace SLib23T1080033.Models.DTOs;

/// <summary>
/// Chi tiết một đầu sách trong phiếu tạm kèm vị trí kệ gợi ý và bản sao đã khớp (nếu có).
/// </summary>
public class LoanRequestItemDTO : LoanRequestItem
{
    public string BookTitle { get; set; } = string.Empty;
    public string? ISBN { get; set; }
    public string AuthorsText { get; set; } = string.Empty;
    public bool BookIsActive { get; set; }

    /// <summary>Số bản sao đang ở trạng thái Available hiện tại của đầu sách này.</summary>
    public int CurrentAvailableCopiesCount { get; set; }

    /// <summary>Vị trí kệ hiện có bản sao sẵn sàng (cập nhật thời gian thực).</summary>
    public string CurrentAvailableLocations { get; set; } = string.Empty;

    /// <summary>Mã vạch của bản sao đã quét khớp khi chốt phiếu mượn.</summary>
    public string? MatchedBarcode { get; set; }
    public string? MatchedCopyCondition { get; set; }

    public string DisplayLocations =>
        !string.IsNullOrWhiteSpace(LocationSummary)
            ? LocationSummary
            : !string.IsNullOrWhiteSpace(CurrentAvailableLocations)
                ? CurrentAvailableLocations
                : "Chưa xếp vị trí kệ";

    public bool IsPending => ItemStatus == DatabaseConstant.LOANREQUESTITEMS_STATUS_PENDING;
    public bool IsFulfilled => ItemStatus == DatabaseConstant.LOANREQUESTITEMS_STATUS_FULFILLED;
    public bool IsSkipped => ItemStatus == DatabaseConstant.LOANREQUESTITEMS_STATUS_SKIPPED;
}
