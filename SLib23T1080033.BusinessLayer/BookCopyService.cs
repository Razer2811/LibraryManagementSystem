using SLib23T1080033.DataLayer.Interfaces;
using SLib23T1080033.Models.Constant;
using SLib23T1080033.Models.DTOs;
using SLib23T1080033.Models.Entities;

namespace SLib23T1080033.BusinessLayer;

/// <summary>
/// Lớp xử lý nghiệp vụ quản lý Bản sao sách (BookCopy).
/// Tách rõ 4 loại cập nhật để đảm bảo toàn vẹn nghiệp vụ lưu thông:
/// 1. UpdateInfoAsync      — Cập nhật thông tin hành chính / nhập kho (Barcode, ngày/giá nhập, ghi chú, vị trí).
/// 2. UpdateLocationAsync  — Chuyển vị trí kệ lưu trữ (xếp kệ / dời kệ).
/// 3. UpdateConditionAsync — Đánh giá / cập nhật tình trạng vật lý (New, Good, Fair, Damaged).
/// 4. UpdateStatusAsync    — Thay đổi trạng thái lưu thông thủ công có kiểm soát (State Machine).
/// </summary>
public class BookCopyService
{
    private const int DefaultPageSize = 10;
    private const int MaximumPageSize = 100;

    private readonly IBookCopyRepository _bookCopyRepository;
    private readonly IBookRepository _bookRepository;
    private readonly ILocationRepository _locationRepository;

    public BookCopyService(
        IBookCopyRepository bookCopyRepository,
        IBookRepository bookRepository,
        ILocationRepository locationRepository)
    {
        _bookCopyRepository = bookCopyRepository ?? throw new ArgumentNullException(nameof(bookCopyRepository));
        _bookRepository = bookRepository ?? throw new ArgumentNullException(nameof(bookRepository));
        _locationRepository = locationRepository ?? throw new ArgumentNullException(nameof(locationRepository));
    }

    public async Task<BookCopyPageDTO> GetPageAsync(
        int bookId,
        string? barcode,
        int? locationId,
        string? status,
        int page = 1,
        int pageSize = DefaultPageSize)
    {
        if (bookId <= 0)
            throw new ArgumentException("Mã đầu sách không hợp lệ.");

        if (locationId.HasValue && locationId <= 0)
            throw new ArgumentException("Vị trí lưu trữ không hợp lệ.");

        if (!string.IsNullOrWhiteSpace(status) && !IsKnownStatus(status))
            throw new ArgumentException("Trạng thái bản sao không hợp lệ.");

        page = Math.Max(page, 1);
        pageSize = pageSize <= 0 ? DefaultPageSize : Math.Min(pageSize, MaximumPageSize);

        return await _bookCopyRepository.GetPageAsync(
            bookId,
            NormalizeOptional(barcode),
            locationId,
            NormalizeOptional(status),
            page,
            pageSize);
    }

    public async Task<BookCopyDTO> GetAsync(int id)
    {
        ValidateId(id);

        return await _bookCopyRepository.GetAsync(id)
            ?? throw new KeyNotFoundException("Không tìm thấy bản sao sách.");
    }

    public async Task<int> AddAsync(BookCopy copy)
    {
        ArgumentNullException.ThrowIfNull(copy);

        if (copy.BookId <= 0)
            throw new ArgumentException("Đầu sách không hợp lệ.");

        var book = await _bookRepository.GetAsync(copy.BookId)
            ?? throw new KeyNotFoundException("Không tìm thấy đầu sách tương ứng.");

        if (!book.IsActive)
            throw new InvalidOperationException("Không thể thêm bản sao cho đầu sách đã ngừng hoạt động.");

        ValidateAdministrativeFields(copy);
        await ValidateLocationAsync(copy.LocationId);

        var condition = string.IsNullOrWhiteSpace(copy.CopyCondition)
            ? DatabaseConstant.BOOKCOPIES_COPYCONDITION_GOOD
            : copy.CopyCondition.Trim();
        if (!IsKnownCondition(condition))
            throw new ArgumentException("Tình trạng vật lý không hợp lệ.");

        var status = string.IsNullOrWhiteSpace(copy.CopyStatus)
            ? DatabaseConstant.BOOKCOPIES_COPYSTATUS_AVAILABLE
            : copy.CopyStatus.Trim();
        if (!IsKnownStatus(status))
            throw new ArgumentException("Trạng thái bản sao không hợp lệ.");

        if (status == DatabaseConstant.BOOKCOPIES_COPYSTATUS_ONLOAN)
            throw new InvalidOperationException("Không thể tạo mới bản sao trực tiếp ở trạng thái Đang mượn.");

        var barcode = copy.Barcode.Trim();
        if (await _bookCopyRepository.BarcodeExistsAsync(barcode))
            throw new InvalidOperationException("Mã vạch bản sao đã tồn tại trong hệ thống.");

        var entity = new BookCopy
        {
            BookId = copy.BookId,
            Barcode = barcode,
            LocationId = copy.LocationId,
            AcquisitionDate = copy.AcquisitionDate,
            AcquisitionPrice = copy.AcquisitionPrice,
            CopyCondition = condition,
            CopyStatus = status,
            Notes = NormalizeOptional(copy.Notes)
        };

        var createdId = await _bookCopyRepository.AddAsync(entity);
        if (createdId <= 0)
            throw new InvalidOperationException("Không thể thêm bản sao sách.");

        return createdId;
    }

    /// <summary>
    /// LOẠI UPDATE 1: Cập nhật thông tin hành chính / nhập kho.
    /// Chỉ sửa Barcode, LocationId, AcquisitionDate, AcquisitionPrice, Notes.
    /// KHÔNG cho sửa trực tiếp CopyStatus hay đổi BookId.
    /// </summary>
    public async Task UpdateInfoAsync(int id, BookCopy submitted)
    {
        ValidateId(id);
        ArgumentNullException.ThrowIfNull(submitted);

        var existing = await GetAsync(id);
        ValidateAdministrativeFields(submitted);

        var locationChanged = existing.LocationId != submitted.LocationId;
        await ValidateLocationAsync(submitted.LocationId, allowInactive: !locationChanged);

        var barcode = submitted.Barcode.Trim();
        if (await _bookCopyRepository.BarcodeExistsAsync(barcode, id))
            throw new InvalidOperationException("Mã vạch đã được sử dụng bởi bản sao khác.");

        existing.Barcode = barcode;
        existing.LocationId = submitted.LocationId;
        existing.AcquisitionDate = submitted.AcquisitionDate;
        existing.AcquisitionPrice = submitted.AcquisitionPrice;
        existing.Notes = NormalizeOptional(submitted.Notes);

        if (await _bookCopyRepository.UpdateInfoAsync(existing) == 0)
            throw new InvalidOperationException("Không thể cập nhật thông tin bản sao.");
    }

    /// <summary>
    /// LOẠI UPDATE 2: Chuyển vị trí lưu trữ (xếp kệ / dời kệ).
    /// Chặn chuyển vị trí đối với bản sao đã mất hoặc đã ngừng lưu thông.
    /// </summary>
    public async Task UpdateLocationAsync(int id, int? locationId)
    {
        ValidateId(id);
        var existing = await GetAsync(id);

        if (existing.CopyStatus is DatabaseConstant.BOOKCOPIES_COPYSTATUS_LOST
            or DatabaseConstant.BOOKCOPIES_COPYSTATUS_WITHDRAWN)
        {
            throw new InvalidOperationException(
                "Không thể xếp kệ cho bản sao đã mất hoặc đã ngừng lưu thông.");
        }

        await ValidateLocationAsync(locationId);

        if (await _bookCopyRepository.UpdateLocationAsync(id, locationId) == 0)
            throw new InvalidOperationException("Không thể cập nhật vị trí lưu trữ.");
    }

    /// <summary>
    /// LOẠI UPDATE 3: Đánh giá / cập nhật tình trạng vật lý (New, Good, Fair, Damaged).
    /// Dùng trong kiểm kê, bảo trì hoặc khi phát hiện sách hư hỏng.
    /// </summary>
    public async Task UpdateConditionAsync(int id, string copyCondition, string? notes = null)
    {
        ValidateId(id);
        _ = await GetAsync(id);

        if (string.IsNullOrWhiteSpace(copyCondition) || !IsKnownCondition(copyCondition))
            throw new ArgumentException("Tình trạng vật lý không hợp lệ.");

        if (notes?.Trim().Length > 500)
            throw new ArgumentException("Ghi chú không được vượt quá 500 ký tự.");

        if (await _bookCopyRepository.UpdateConditionAsync(id, copyCondition.Trim(), NormalizeOptional(notes)) == 0)
            throw new InvalidOperationException("Không thể cập nhật tình trạng vật lý của bản sao.");
    }

    /// <summary>
    /// LOẠI UPDATE 4: Thay đổi trạng thái lưu thông thủ công có kiểm soát theo quy tắc chuyển trạng thái.
    /// - Không cho gán thủ công sang OnLoan (chỉ nghiệp vụ Mượn sách được chuyển).
    /// - Không cho đổi thủ công bản sao đang OnLoan (phải xử lý ở nghiệp vụ Trả sách).
    /// </summary>
    public async Task UpdateStatusAsync(int id, string newStatus, string? notes = null)
    {
        ValidateId(id);
        var existing = await GetAsync(id);

        if (string.IsNullOrWhiteSpace(newStatus) || !IsKnownStatus(newStatus))
            throw new ArgumentException("Trạng thái mới không hợp lệ.");

        if (notes?.Trim().Length > 500)
            throw new ArgumentException("Ghi chú không được vượt quá 500 ký tự.");

        var target = newStatus.Trim();
        var current = existing.CopyStatus;

        if (target == current)
            throw new InvalidOperationException("Bản sao đã ở trạng thái này.");

        if (current == DatabaseConstant.BOOKCOPIES_COPYSTATUS_ONLOAN)
            throw new InvalidOperationException(
                "Bản sao đang được độc giả mượn. Vui lòng xử lý qua chức năng Trả sách thay vì đổi trạng thái thủ công.");

        if (target == DatabaseConstant.BOOKCOPIES_COPYSTATUS_ONLOAN)
            throw new InvalidOperationException(
                "Không thể đặt thủ công trạng thái Đang mượn. Trạng thái này chỉ được cập nhật khi lập phiếu mượn.");

        var allowed = IsAllowedManualTransition(current, target);
        if (!allowed)
            throw new InvalidOperationException(
                $"Không cho phép chuyển trực tiếp từ trạng thái '{current}' sang '{target}'.");

        if (await _bookCopyRepository.UpdateStatusAsync(id, current, target, NormalizeOptional(notes)) == 0)
            throw new InvalidOperationException("Trạng thái bản sao đã thay đổi. Vui lòng tải lại trang.");
    }

    /// <summary>
    /// Xóa vật lý bản sao: chỉ cho phép khi bản sao CHƯA từng nằm trong lịch sử mượn trả và không đang mượn.
    /// Nếu đã từng được mượn, thủ thư cần dùng thao tác Ngừng lưu thông (Withdrawn).
    /// </summary>
    public async Task DeleteAsync(int id)
    {
        ValidateId(id);
        var existing = await GetAsync(id);

        if (existing.CopyStatus == DatabaseConstant.BOOKCOPIES_COPYSTATUS_ONLOAN)
            throw new InvalidOperationException("Không thể xóa bản sao đang được mượn.");

        if (await _bookCopyRepository.IsInUseAsync(id))
            throw new InvalidOperationException(
                "Bản sao đã có lịch sử mượn trả nên không thể xóa. Hãy chuyển sang trạng thái 'Ngừng lưu thông'.");

        if (await _bookCopyRepository.DeleteAsync(id) == 0)
            throw new InvalidOperationException("Không thể xóa bản sao sách.");
    }

    private static bool IsAllowedManualTransition(string current, string target) => (current, target) switch
    {
        (DatabaseConstant.BOOKCOPIES_COPYSTATUS_AVAILABLE, DatabaseConstant.BOOKCOPIES_COPYSTATUS_RESERVED) => true,
        (DatabaseConstant.BOOKCOPIES_COPYSTATUS_AVAILABLE, DatabaseConstant.BOOKCOPIES_COPYSTATUS_LOST) => true,
        (DatabaseConstant.BOOKCOPIES_COPYSTATUS_AVAILABLE, DatabaseConstant.BOOKCOPIES_COPYSTATUS_WITHDRAWN) => true,

        (DatabaseConstant.BOOKCOPIES_COPYSTATUS_RESERVED, DatabaseConstant.BOOKCOPIES_COPYSTATUS_AVAILABLE) => true,
        (DatabaseConstant.BOOKCOPIES_COPYSTATUS_RESERVED, DatabaseConstant.BOOKCOPIES_COPYSTATUS_LOST) => true,
        (DatabaseConstant.BOOKCOPIES_COPYSTATUS_RESERVED, DatabaseConstant.BOOKCOPIES_COPYSTATUS_WITHDRAWN) => true,

        (DatabaseConstant.BOOKCOPIES_COPYSTATUS_LOST, DatabaseConstant.BOOKCOPIES_COPYSTATUS_AVAILABLE) => true,
        (DatabaseConstant.BOOKCOPIES_COPYSTATUS_LOST, DatabaseConstant.BOOKCOPIES_COPYSTATUS_WITHDRAWN) => true,

        (DatabaseConstant.BOOKCOPIES_COPYSTATUS_WITHDRAWN, DatabaseConstant.BOOKCOPIES_COPYSTATUS_AVAILABLE) => true,

        _ => false
    };

    private async Task ValidateLocationAsync(int? locationId, bool allowInactive = false)
    {
        if (!locationId.HasValue)
            return;

        if (locationId <= 0)
            throw new ArgumentException("Vị trí lưu trữ không hợp lệ.");

        var location = await _locationRepository.GetAsync(locationId.Value)
            ?? throw new ArgumentException("Vị trí lưu trữ không tồn tại.");

        if (!location.IsActive && !allowInactive)
            throw new ArgumentException("Không thể chọn vị trí lưu trữ đã ngừng hoạt động.");
    }

    private static void ValidateAdministrativeFields(BookCopy copy)
    {
        if (string.IsNullOrWhiteSpace(copy.Barcode))
            throw new ArgumentException("Mã vạch bản sao không được để trống.");

        if (copy.Barcode.Trim().Length > 50)
            throw new ArgumentException("Mã vạch không được vượt quá 50 ký tự.");

        if (copy.AcquisitionDate.HasValue && copy.AcquisitionDate.Value.Date > DateTime.Today)
            throw new ArgumentException("Ngày tiếp nhận không được ở tương lai.");

        if (copy.AcquisitionPrice.HasValue && copy.AcquisitionPrice < 0)
            throw new ArgumentException("Giá tiếp nhận không được nhỏ hơn 0.");

        if (copy.Notes?.Trim().Length > 500)
            throw new ArgumentException("Ghi chú không được vượt quá 500 ký tự.");
    }

    private static bool IsKnownCondition(string condition) => condition.Trim() is
        DatabaseConstant.BOOKCOPIES_COPYCONDITION_NEW or
        DatabaseConstant.BOOKCOPIES_COPYCONDITION_GOOD or
        DatabaseConstant.BOOKCOPIES_COPYCONDITION_FAIR or
        DatabaseConstant.BOOKCOPIES_COPYCONDITION_DAMAGED;

    private static bool IsKnownStatus(string status) => status.Trim() is
        DatabaseConstant.BOOKCOPIES_COPYSTATUS_AVAILABLE or
        DatabaseConstant.BOOKCOPIES_COPYSTATUS_ONLOAN or
        DatabaseConstant.BOOKCOPIES_COPYSTATUS_RESERVED or
        DatabaseConstant.BOOKCOPIES_COPYSTATUS_LOST or
        DatabaseConstant.BOOKCOPIES_COPYSTATUS_WITHDRAWN;

    private static string? NormalizeOptional(string? value)
        => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static void ValidateId(int id)
    {
        if (id <= 0)
            throw new ArgumentException("Mã bản sao không hợp lệ.");
    }
}
