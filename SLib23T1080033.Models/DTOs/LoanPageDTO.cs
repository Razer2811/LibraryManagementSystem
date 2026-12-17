namespace SLib23T1080033.Models.DTOs;

public class LoanPageDTO
{
    public IReadOnlyList<LoanDTO> Items { get; init; } = [];
    public int Page { get; init; }
    public int PageSize { get; init; }
    public int TotalCount { get; init; }
    public int TotalPages => PageSize <= 0
        ? 0
        : (int)Math.Ceiling((double)TotalCount / PageSize);

    public int AllLoansCount { get; init; }
    public int ActiveLoansCount { get; init; }
    public int CompletedLoansCount { get; init; }
    public int OverdueItemsCount { get; init; }
    public int PendingRequestsCount { get; init; }
}
