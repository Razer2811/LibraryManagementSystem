using SLib23T1080033.Models.Entities;

namespace SLib23T1080033.Models.DTOs;

/// <summary>
/// DTO mở rộng từ thực thể <see cref="Book"/> để hiển thị đầy đủ thông tin
/// nhà xuất bản, ngôn ngữ, danh sách tác giả, phân loại và thống kê bản sao.
/// </summary>
public class BookDTO : Book
{
    public string? PublisherName { get; set; }
    public string? LanguageName { get; set; }

    /// <summary>Tên các tác giả của đầu sách, phân cách bởi dấu phẩy.</summary>
    public string AuthorsText { get; set; } = string.Empty;

    /// <summary>Tên các phân loại đã gán cho đầu sách, phân cách bởi dấu phẩy.</summary>
    public string CategoriesText { get; set; } = string.Empty;

    /// <summary>Tổng số bản sao vật lý thuộc đầu sách.</summary>
    public int TotalCopies { get; set; }

    /// <summary>Số bản sao đang sẵn sàng cho mượn (Available).</summary>
    public int AvailableCopies { get; set; }
}
