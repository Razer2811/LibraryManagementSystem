using System.Text.RegularExpressions;
using SLib23T1080033.Models.Constant;
using SLib23T1080033.Models.Entities;

namespace SLib23T1080033.Models.DTOs;

/// <summary>
/// DTO mở rộng từ <see cref="LoanItem"/> kèm thông tin đầu sách, bản sao, vị trí kệ, độc giả và phiếu mượn.
/// Dùng cho chi tiết phiếu mượn, in phiếu, gia hạn và danh sách trả sách.
/// </summary>
public class LoanItemDTO : LoanItem
{
    private static readonly Regex RenewalTagPattern = new(@"\[Gia hạn #\d+", RegexOptions.Compiled);

    public string LoanCode { get; set; } = string.Empty;
    public string LoanStatus { get; set; } = string.Empty;
    public DateTime BorrowedAt { get; set; }

    public int MemberId { get; set; }
    public string MemberCode { get; set; } = string.Empty;
    public string MemberFullName { get; set; } = string.Empty;
    public string? MemberPhone { get; set; }
    public string MemberStatus { get; set; } = DatabaseConstant.MEMBERS_MEMBERSTATUS_ACTIVE;
    public DateTime? MemberExpiredAt { get; set; }
    public int MemberLoanPeriodDays { get; set; } = 14;
    public int MemberMaxRenewals { get; set; }

    public int BookId { get; set; }
    public string BookTitle { get; set; } = string.Empty;
    public string? ISBN { get; set; }
    public string Barcode { get; set; } = string.Empty;
    public string CopyCondition { get; set; } = DatabaseConstant.BOOKCOPIES_COPYCONDITION_GOOD;
    public string CopyStatus { get; set; } = DatabaseConstant.BOOKCOPIES_COPYSTATUS_ONLOAN;

    public int? LocationId { get; set; }
    public string? LocationName { get; set; }
    public string? Floor { get; set; }
    public string? Room { get; set; }
    public string? Shelf { get; set; }

    public string LocationDisplay
    {
        get
        {
            if (LocationId is null)
                return "Chưa xếp vị trí";

            var parts = new[] { Floor, Room, Shelf }
                .Where(p => !string.IsNullOrWhiteSpace(p))
                .ToArray();

            if (parts.Length > 0)
                return string.Join(" · ", parts);

            return string.IsNullOrWhiteSpace(LocationName)
                ? $"Vị trí #{LocationId}"
                : LocationName;
        }
    }

    public bool IsBorrowed => ItemStatus == DatabaseConstant.LOANITEMS_ITEMSTATUS_BORROWED;
    public bool IsOverdue => IsBorrowed && DueAt < DateTime.Now;
    public bool IsDueSoon => IsBorrowed && !IsOverdue && DueAt <= DateTime.Now.AddDays(2);
    public int OverdueDays => IsOverdue ? Math.Max(1, (int)Math.Ceiling((DateTime.Now.Date - DueAt.Date).TotalDays)) : 0;

    /// <summary>Số lần bản sao này đã được gia hạn (trích xuất từ nhật ký gia hạn trong Notes).</summary>
    public int RenewalCount => string.IsNullOrWhiteSpace(Notes)
        ? 0
        : RenewalTagPattern.Matches(Notes).Count;

    public bool IsMemberCardExpired => MemberExpiredAt.HasValue && MemberExpiredAt.Value.Date < DateTime.Today;

    public bool CanRenew =>
        IsBorrowed
        && LoanStatus == DatabaseConstant.LOANS_LOANSTATUS_ACTIVE
        && !IsOverdue
        && MemberStatus == DatabaseConstant.MEMBERS_MEMBERSTATUS_ACTIVE
        && !IsMemberCardExpired
        && MemberMaxRenewals > 0
        && RenewalCount < MemberMaxRenewals;
}
