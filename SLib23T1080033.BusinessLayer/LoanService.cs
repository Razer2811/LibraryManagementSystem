using SLib23T1080033.DataLayer.Interfaces;
using SLib23T1080033.Models.Constant;
using SLib23T1080033.Models.DTOs;

namespace SLib23T1080033.BusinessLayer;

public class LoanService
{
    private const int DefaultPageSize = 10;
    private const int MaximumPageSize = 100;

    private readonly ILoanRepository _loanRepository;

    public LoanService(ILoanRepository loanRepository)
    {
        _loanRepository = loanRepository ?? throw new ArgumentNullException(nameof(loanRepository));
    }

    public async Task<LoanPageDTO> GetPageAsync(
        string? status = null,
        string? keyword = null,
        bool onlyOverdue = false,
        int page = 1,
        int pageSize = DefaultPageSize)
    {
        var normalizedStatus = NormalizeLoanStatusFilter(status);
        page = Math.Max(page, 1);
        pageSize = pageSize <= 0 ? DefaultPageSize : Math.Min(pageSize, MaximumPageSize);

        return await _loanRepository.GetPageAsync(
            normalizedStatus,
            NormalizeOptional(keyword),
            onlyOverdue,
            page,
            pageSize);
    }

    public async Task<IReadOnlyList<LoanDTO>> ListForPrintAsync(
        string? status = null,
        string? keyword = null,
        bool onlyOverdue = false)
    {
        var normalizedStatus = NormalizeLoanStatusFilter(status);
        return await _loanRepository.ListForPrintAsync(
            normalizedStatus,
            NormalizeOptional(keyword),
            onlyOverdue);
    }

    public async Task<LoanDetailDTO> GetDetailAsync(int loanId)
    {
        if (loanId <= 0)
            throw new ArgumentException("Mã phiếu mượn không hợp lệ.");

        return await _loanRepository.GetDetailAsync(loanId)
            ?? throw new KeyNotFoundException("Không tìm thấy phiếu mượn.");
    }

    public async Task<IReadOnlyList<MemberBorrowLookupDTO>> SearchMembersForBorrowAsync(
        string? keyword,
        int limit = 15)
    {
        limit = Math.Clamp(limit, 1, 50);
        return await _loanRepository.SearchMembersForBorrowAsync(NormalizeOptional(keyword), limit);
    }

    public async Task<MemberBorrowLookupDTO> GetMemberForBorrowAsync(int memberId)
    {
        if (memberId <= 0)
            throw new ArgumentException("Mã độc giả không hợp lệ.");

        return await _loanRepository.GetMemberForBorrowAsync(memberId)
            ?? throw new KeyNotFoundException("Không tìm thấy thông tin độc giả.");
    }

    public async Task<BookCopyBorrowLookupDTO> LookupBookCopyByBarcodeAsync(string? barcode)
    {
        var normalized = NormalizeOptional(barcode)?.ToUpperInvariant();
        if (string.IsNullOrEmpty(normalized))
            throw new ArgumentException("Vui lòng nhập hoặc quét mã vạch bản sao sách.");

        var copy = await _loanRepository.GetBookCopyByBarcodeAsync(normalized)
            ?? throw new KeyNotFoundException($"Không tìm thấy bản sao có mã vạch '{normalized}'.");

        if (!copy.BookIsActive)
            throw new InvalidOperationException($"Đầu sách \"{copy.BookTitle}\" đã ngừng hoạt động, không thể cho mượn.");

        if (copy.CopyStatus != DatabaseConstant.BOOKCOPIES_COPYSTATUS_AVAILABLE)
        {
            var statusVi = copy.CopyStatus switch
            {
                DatabaseConstant.BOOKCOPIES_COPYSTATUS_ONLOAN => "Đang được mượn",
                DatabaseConstant.BOOKCOPIES_COPYSTATUS_RESERVED => "Đã đặt trước",
                DatabaseConstant.BOOKCOPIES_COPYSTATUS_LOST => "Bị mất",
                DatabaseConstant.BOOKCOPIES_COPYSTATUS_WITHDRAWN => "Ngừng lưu thông",
                _ => copy.CopyStatus
            };
            throw new InvalidOperationException($"Bản sao '{copy.Barcode}' hiện đang ở trạng thái '{statusVi}', không thể mượn.");
        }

        return copy;
    }

    public async Task<IReadOnlyList<BookCopyBorrowLookupDTO>> SearchAvailableBookCopiesAsync(
        string? keyword,
        int limit = 20)
    {
        limit = Math.Clamp(limit, 1, 50);
        return await _loanRepository.SearchAvailableBookCopiesAsync(NormalizeOptional(keyword), limit);
    }

    public async Task<(int LoanId, string LoanCode)> CreateLoanAsync(CreateLoanRequestDTO request)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.MemberId <= 0)
            throw new ArgumentException("Vui lòng chọn bạn đọc cần mượn sách.");

        if (request.Items is null || request.Items.Count == 0)
            throw new ArgumentException("Vui lòng chọn ít nhất một bản sao sách để lập phiếu mượn.");

        if (request.Notes?.Trim().Length > 500)
            throw new ArgumentException("Ghi chú phiếu mượn không được vượt quá 500 ký tự.");

        var member = await _loanRepository.GetMemberForBorrowAsync(request.MemberId)
            ?? throw new KeyNotFoundException("Không tìm thấy hồ sơ độc giả.");

        if (!member.CanBorrow)
            throw new InvalidOperationException(member.BlockReason ?? "Độc giả hiện không đủ điều kiện mượn sách.");

        var seenCopyIds = new HashSet<int>();
        var preparedItems = new List<(int BookCopyId, DateTime DueAt, string? Notes)>(request.Items.Count);
        var defaultLoanDays = member.LoanPeriodDays > 0 ? member.LoanPeriodDays : 14;
        var defaultDueAt = DateTime.Today.AddDays(defaultLoanDays).AddHours(23).AddMinutes(59).AddSeconds(59);

        foreach (var item in request.Items)
        {
            if (item.BookCopyId <= 0)
                throw new ArgumentException("Danh sách sách mượn có mã bản sao không hợp lệ.");

            if (!seenCopyIds.Add(item.BookCopyId))
                throw new ArgumentException("Không thể thêm trùng cùng một bản sao sách trong một phiếu mượn.");

            if (item.Notes?.Trim().Length > 500)
                throw new ArgumentException("Ghi chú dòng sách không được vượt quá 500 ký tự.");

            var dueAt = item.DueAt.HasValue
                ? item.DueAt.Value.Date.AddHours(23).AddMinutes(59).AddSeconds(59)
                : defaultDueAt;

            if (dueAt.Date < DateTime.Today)
                throw new ArgumentException("Hạn trả sách không được nhỏ hơn ngày hiện tại.");

            preparedItems.Add((item.BookCopyId, dueAt, NormalizeOptional(item.Notes)));
        }

        if (preparedItems.Count > member.RemainingQuota)
        {
            throw new InvalidOperationException(
                $"Độc giả {member.FullName} chỉ còn được mượn tối đa {member.RemainingQuota} cuốn nữa (đang mượn {member.CurrentBorrowedCount}/{member.MaxActiveLoans}).");
        }

        return await _loanRepository.CreateLoanAsync(
            request.MemberId,
            request.EmployeeId,
            NormalizeOptional(request.Notes),
            preparedItems);
    }

    public async Task<ReturnItemPageDTO> GetReturnItemsPageAsync(
        string? tab = "borrowed",
        string? keyword = null,
        int page = 1,
        int pageSize = DefaultPageSize)
    {
        page = Math.Max(page, 1);
        pageSize = pageSize <= 0 ? DefaultPageSize : Math.Min(pageSize, MaximumPageSize);

        return await _loanRepository.GetReturnItemsPageAsync(
            tab,
            NormalizeOptional(keyword),
            page,
            pageSize);
    }

    public async Task<(int LoanId, string NewCopyStatus)> ReturnItemAsync(
        int loanItemId,
        string returnCondition,
        string? notes = null,
        bool markWithdrawnIfDamaged = false)
    {
        if (loanItemId <= 0)
            throw new ArgumentException("Mã chi tiết mượn không hợp lệ.");

        var condition = NormalizeAndValidateCondition(returnCondition);
        if (notes?.Trim().Length > 500)
            throw new ArgumentException("Ghi chú trả sách không được vượt quá 500 ký tự.");

        return await _loanRepository.ReturnItemAsync(
            loanItemId,
            condition,
            NormalizeOptional(notes),
            markWithdrawnIfDamaged);
    }

    public async Task<int> ReturnAllItemsInLoanAsync(int loanId, string returnCondition, string? notes = null)
    {
        if (loanId <= 0)
            throw new ArgumentException("Mã phiếu mượn không hợp lệ.");

        var condition = NormalizeAndValidateCondition(returnCondition);
        if (notes?.Trim().Length > 500)
            throw new ArgumentException("Ghi chú trả sách không được vượt quá 500 ký tự.");

        return await _loanRepository.ReturnAllItemsInLoanAsync(loanId, condition, NormalizeOptional(notes));
    }

    public async Task<int> MarkItemLostAsync(int loanItemId, string? notes = null)
    {
        if (loanItemId <= 0)
            throw new ArgumentException("Mã chi tiết mượn không hợp lệ.");

        if (notes?.Trim().Length > 500)
            throw new ArgumentException("Ghi chú báo mất không được vượt quá 500 ký tự.");

        return await _loanRepository.MarkItemLostAsync(loanItemId, NormalizeOptional(notes));
    }

    public async Task<(int LoanId, DateTime NewDueAt, int NewRenewalCount, int MaxRenewals)> RenewItemAsync(
        int loanItemId,
        string? notes = null)
    {
        if (loanItemId <= 0)
            throw new ArgumentException("Mã chi tiết mượn không hợp lệ.");

        if (notes?.Trim().Length > 200)
            throw new ArgumentException("Ghi chú gia hạn không được vượt quá 200 ký tự.");

        var item = await _loanRepository.GetLoanItemAsync(loanItemId)
            ?? throw new KeyNotFoundException("Không tìm thấy dòng mượn sách.");

        if (!item.IsBorrowed || item.LoanStatus != DatabaseConstant.LOANS_LOANSTATUS_ACTIVE)
            throw new InvalidOperationException("Chỉ có thể gia hạn bản sao đang được mượn.");

        if (item.MemberStatus != DatabaseConstant.MEMBERS_MEMBERSTATUS_ACTIVE || item.IsMemberCardExpired)
            throw new InvalidOperationException("Thẻ độc giả không ở trạng thái hoạt động hoặc đã hết hạn, không thể gia hạn.");

        if (item.IsOverdue)
            throw new InvalidOperationException("Tài liệu đã quá hạn trả, vui lòng thực hiện trả sách thay vì gia hạn.");

        if (item.MemberMaxRenewals <= 0)
            throw new InvalidOperationException("Loại độc giả này không được phép gia hạn mượn sách.");

        if (item.RenewalCount >= item.MemberMaxRenewals)
            throw new InvalidOperationException(
                $"Bản sao {item.Barcode} đã hết lượt gia hạn ({item.RenewalCount}/{item.MemberMaxRenewals} lần).");

        var extendDays = item.MemberLoanPeriodDays > 0 ? item.MemberLoanPeriodDays : 14;
        var nextCount = item.RenewalCount + 1;

        var newDueAt = await _loanRepository.RenewItemAsync(
            loanItemId,
            extendDays,
            nextCount,
            NormalizeOptional(notes));

        return (item.LoanId, newDueAt, nextCount, item.MemberMaxRenewals);
    }

    public async Task CancelLoanAsync(int loanId, string? reason = null)
    {
        if (loanId <= 0)
            throw new ArgumentException("Mã phiếu mượn không hợp lệ.");

        if (reason?.Trim().Length > 400)
            throw new ArgumentException("Lý do hủy phiếu không được vượt quá 400 ký tự.");

        await _loanRepository.CancelLoanAsync(loanId, NormalizeOptional(reason));
    }

    public Task<DashboardSummaryDTO> GetDashboardSummaryAsync()
        => _loanRepository.GetDashboardSummaryAsync();

    private static string? NormalizeLoanStatusFilter(string? status)
    {
        if (string.IsNullOrWhiteSpace(status))
            return null;

        var trimmed = status.Trim();
        return trimmed switch
        {
            _ when trimmed.Equals(DatabaseConstant.LOANS_LOANSTATUS_ACTIVE, StringComparison.OrdinalIgnoreCase)
                => DatabaseConstant.LOANS_LOANSTATUS_ACTIVE,
            _ when trimmed.Equals(DatabaseConstant.LOANS_LOANSTATUS_COMPLETED, StringComparison.OrdinalIgnoreCase)
                => DatabaseConstant.LOANS_LOANSTATUS_COMPLETED,
            _ when trimmed.Equals(DatabaseConstant.LOANS_LOANSTATUS_CANCELLED, StringComparison.OrdinalIgnoreCase)
                => DatabaseConstant.LOANS_LOANSTATUS_CANCELLED,
            _ => null
        };
    }

    private static string NormalizeAndValidateCondition(string? rawCondition)
    {
        if (string.IsNullOrWhiteSpace(rawCondition))
            return DatabaseConstant.LOANITEMS_RETURNCONDITION_GOOD;

        var trimmed = rawCondition.Trim();
        return trimmed switch
        {
            _ when trimmed.Equals(DatabaseConstant.LOANITEMS_RETURNCONDITION_NEW, StringComparison.OrdinalIgnoreCase)
                => DatabaseConstant.LOANITEMS_RETURNCONDITION_NEW,
            _ when trimmed.Equals(DatabaseConstant.LOANITEMS_RETURNCONDITION_GOOD, StringComparison.OrdinalIgnoreCase)
                => DatabaseConstant.LOANITEMS_RETURNCONDITION_GOOD,
            _ when trimmed.Equals(DatabaseConstant.LOANITEMS_RETURNCONDITION_FAIR, StringComparison.OrdinalIgnoreCase)
                => DatabaseConstant.LOANITEMS_RETURNCONDITION_FAIR,
            _ when trimmed.Equals(DatabaseConstant.LOANITEMS_RETURNCONDITION_DAMAGED, StringComparison.OrdinalIgnoreCase)
                => DatabaseConstant.LOANITEMS_RETURNCONDITION_DAMAGED,
            _ => throw new ArgumentException("Tình trạng sách khi trả không hợp lệ.")
        };
    }

    private static string? NormalizeOptional(string? value)
        => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
