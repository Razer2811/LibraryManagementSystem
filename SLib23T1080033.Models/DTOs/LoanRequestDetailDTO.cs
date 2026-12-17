namespace SLib23T1080033.Models.DTOs;

/// <summary>
/// Chi tiết đầy đủ của một phiếu tạm, gồm thông tin phiếu, trạng thái hạn mức hiện tại của bạn đọc và danh sách đầu sách cần lấy.
/// </summary>
public class LoanRequestDetailDTO
{
    public LoanRequestDTO Request { get; set; } = new();
    public MemberBorrowLookupDTO Member { get; set; } = new();
    public IReadOnlyList<LoanRequestItemDTO> Items { get; set; } = [];
}
