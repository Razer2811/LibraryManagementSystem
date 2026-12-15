namespace SLib23T1080033.Models.DTOs;

/// <summary>
/// Yêu cầu lập phiếu mượn sách mới (gồm bạn đọc + danh sách bản sao mượn).
/// </summary>
public class CreateLoanRequestDTO
{
    public int MemberId { get; set; }
    public int? EmployeeId { get; set; }
    public string? Notes { get; set; }
    public List<CreateLoanItemRequestDTO> Items { get; set; } = [];
}

public class CreateLoanItemRequestDTO
{
    public int BookCopyId { get; set; }
    public DateTime? DueAt { get; set; }
    public string? Notes { get; set; }
}
