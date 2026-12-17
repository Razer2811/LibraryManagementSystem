namespace SLib23T1080033.Models.DTOs;

/// <summary>
/// Dữ liệu gửi lên khi lập phiếu tạm (chỉ định bạn đọc + danh sách đầu sách cần đi lấy).
/// </summary>
public class CreateLoanRequestSlipDTO
{
    public int MemberId { get; set; }
    public int? EmployeeId { get; set; }
    public string? Notes { get; set; }
    public List<int> BookIds { get; set; } = [];
}
