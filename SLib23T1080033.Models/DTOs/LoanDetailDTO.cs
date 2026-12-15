namespace SLib23T1080033.Models.DTOs;

public class LoanDetailDTO
{
    public LoanDTO Loan { get; init; } = new();
    public IReadOnlyList<LoanItemDTO> Items { get; init; } = [];
}
