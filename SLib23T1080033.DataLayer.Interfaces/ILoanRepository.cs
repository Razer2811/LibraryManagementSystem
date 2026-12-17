using SLib23T1080033.Models.DTOs;

namespace SLib23T1080033.DataLayer.Interfaces;

public interface ILoanRepository
{
    Task<LoanPageDTO> GetPageAsync(
        string? status,
        string? keyword,
        bool onlyOverdue,
        int page,
        int pageSize);

    Task<IReadOnlyList<LoanDTO>> ListForPrintAsync(
        string? status,
        string? keyword,
        bool onlyOverdue);

    Task<LoanDetailDTO?> GetDetailAsync(int loanId);

    Task<IReadOnlyList<MemberBorrowLookupDTO>> SearchMembersForBorrowAsync(
        string? keyword,
        int limit = 15);

    Task<MemberBorrowLookupDTO?> GetMemberForBorrowAsync(int memberId);

    Task<BookCopyBorrowLookupDTO?> GetBookCopyByBarcodeAsync(string barcode);

    Task<IReadOnlyList<BookCopyBorrowLookupDTO>> SearchAvailableBookCopiesAsync(
        string? keyword,
        int limit = 20);

    Task<(int LoanId, string LoanCode)> CreateLoanAsync(
        int memberId,
        int? employeeId,
        string? notes,
        IReadOnlyList<(int BookCopyId, DateTime DueAt, string? Notes)> items);

    Task<ReturnItemPageDTO> GetReturnItemsPageAsync(
        string? tab,
        string? keyword,
        int page,
        int pageSize);

    Task<LoanItemDTO?> GetLoanItemAsync(int loanItemId);

    Task<(int LoanId, string NewCopyStatus)> ReturnItemAsync(
        int loanItemId,
        string returnCondition,
        string? notes,
        bool markWithdrawnIfDamaged = false);

    Task<int> ReturnAllItemsInLoanAsync(int loanId, string returnCondition, string? notes);

    Task<int> MarkItemLostAsync(int loanItemId, string? notes);

    Task<DateTime> RenewItemAsync(int loanItemId, int extendDays, int newRenewalNumber, string? notes);

    Task<bool> CancelLoanAsync(int loanId, string? reason);

    Task<DashboardSummaryDTO> GetDashboardSummaryAsync();

    // --- Nghiệp vụ Phiếu tạm (yêu cầu lấy sách trước khi quét mã vạch lập phiếu mượn chính thức) ---
    Task EnsureLoanRequestSchemaAsync();

    Task<IReadOnlyList<BookBorrowLookupDTO>> SearchAvailableBooksForRequestAsync(
        string? keyword,
        int limit = 20);

    Task<(int LoanRequestId, string RequestCode)> CreateLoanRequestAsync(
        int memberId,
        int? employeeId,
        string? notes,
        IReadOnlyList<int> bookIds);

    Task<LoanRequestPageDTO> GetLoanRequestsPageAsync(
        string? status,
        string? keyword,
        int page,
        int pageSize);

    Task<LoanRequestDetailDTO?> GetLoanRequestDetailAsync(int loanRequestId);

    Task<(int LoanId, string LoanCode)> ConfirmLoanFromRequestAsync(
        int loanRequestId,
        int? employeeId,
        string? notes,
        IReadOnlyList<(int LoanRequestItemId, int BookCopyId, DateTime DueAt, string? Notes)> matchedItems);

    Task<bool> CancelLoanRequestAsync(int loanRequestId, string? reason);
}
