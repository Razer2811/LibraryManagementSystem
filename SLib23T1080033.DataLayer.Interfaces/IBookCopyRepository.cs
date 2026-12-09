using SLib23T1080033.Models.DTOs;
using SLib23T1080033.Models.Entities;

namespace SLib23T1080033.DataLayer.Interfaces;

public interface IBookCopyRepository
{
    Task<BookCopyPageDTO> GetPageAsync(
        int bookId,
        string? barcode,
        int? locationId,
        string? status,
        int page,
        int pageSize);

    Task<BookCopyDTO?> GetAsync(int id);

    /// <summary>Lấy toàn bộ bản sao của một đầu sách (phục vụ in nhãn mã vạch hàng loạt).</summary>
    Task<IReadOnlyList<BookCopyDTO>> ListByBookAsync(int bookId);

    /// <summary>Thêm bản sao mới và trả về BookCopyId vừa được tạo.</summary>
    Task<int> AddAsync(BookCopy copy);

    /// <summary>Thêm đồng loạt nhiều bản sao trong một transaction và trả về số dòng đã chèn.</summary>
    Task<int> AddBatchAsync(IReadOnlyList<BookCopy> copies);

    /// <summary>Lấy danh sách mã vạch hiện có bắt đầu bằng tiền tố để sinh số thứ tự tiếp theo.</summary>
    Task<IReadOnlyList<string>> GetBarcodesByPrefixAsync(string prefix);

    /// <summary>Loại Update 1: Cập nhật thông tin hành chính / nhập kho (không tự ý đổi CopyStatus hay BookId).</summary>
    Task<int> UpdateInfoAsync(BookCopy copy);

    /// <summary>Loại Update 2: Chuyển vị trí kệ lưu trữ.</summary>
    Task<int> UpdateLocationAsync(int id, int? locationId);

    /// <summary>Chuyển vị trí kệ hàng loạt cho nhiều bản sao hợp lệ cùng đầu sách.</summary>
    Task<int> UpdateLocationsBatchAsync(int bookId, IReadOnlyList<int> copyIds, int? locationId);

    /// <summary>Loại Update 3: Đánh giá / cập nhật tình trạng vật lý (New, Good, Fair, Damaged) và ghi chú.</summary>
    Task<int> UpdateConditionAsync(int id, string copyCondition, string? notes);

    /// <summary>Loại Update 4: Thay đổi trạng thái lưu thông có kiểm tra trạng thái hiện tại (optimistic check).</summary>
    Task<int> UpdateStatusAsync(int id, string currentStatus, string newStatus, string? notes = null);

    Task<int> DeleteAsync(int id);

    Task<bool> BarcodeExistsAsync(string barcode, int? exceptBookCopyId = null);

    /// <summary>Kiểm tra bản sao đã từng xuất hiện trong lịch sử mượn (LoanItems) chưa.</summary>
    Task<bool> IsInUseAsync(int id);
}
