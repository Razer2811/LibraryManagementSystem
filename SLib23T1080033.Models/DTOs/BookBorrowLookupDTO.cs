namespace SLib23T1080033.Models.DTOs;

/// <summary>
/// Thông tin đầu sách kèm tổng hợp số lượng bản sao sẵn sàng và vị trí khu/tầng/phòng/kệ
/// để thủ thư lập phiếu tạm chỉ đường cho độc giả đến lấy sách.
/// </summary>
public class BookBorrowLookupDTO
{
    public int BookId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? ISBN { get; set; }
    public string? CoverImagePath { get; set; }
    public string AuthorsText { get; set; } = string.Empty;
    public bool IsActive { get; set; }

    public int TotalCopies { get; set; }
    public int AvailableCopiesCount { get; set; }

    /// <summary>
    /// Chuỗi tóm tắt các vị trí kệ đang có bản sao sẵn sàng, ví dụ: "Tầng 1 · Phòng đọc A · Kệ A1 (2 cuốn); Tầng 2 · Kệ B2 (1 cuốn)".
    /// </summary>
    public string AvailableLocationsSummary { get; set; } = string.Empty;
}
