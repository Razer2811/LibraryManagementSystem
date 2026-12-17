namespace SLib23T1080033.Models.DTOs;

/// <summary>
/// Dữ liệu gửi lên khi thủ thư đã quét mã vạch các bản sao độc giả mang về từ phiếu tạm để lập phiếu mượn chính thức.
/// </summary>
public class ConfirmLoanFromRequestDTO
{
    public int LoanRequestId { get; set; }
    public int? EmployeeId { get; set; }
    public string? Notes { get; set; }
    public List<ConfirmLoanFromRequestItemDTO> Items { get; set; } = [];
}

public class ConfirmLoanFromRequestItemDTO
{
    public int LoanRequestItemId { get; set; }
    public int BookCopyId { get; set; }
    public DateTime? DueAt { get; set; }
    public string? Notes { get; set; }
}
