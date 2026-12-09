using System.ComponentModel.DataAnnotations;

namespace SLib23T1080033.WebApp.Models;

/// <summary>
/// ViewModel cho bước thêm mới đầu sách (chỉ gồm các thông tin cơ bản).
/// </summary>
public class CreateBookViewModel
{
    [Required(ErrorMessage = "Tên sách không được để trống.")]
    [StringLength(300, ErrorMessage = "Tên sách không được vượt quá 300 ký tự.")]
    public string Title { get; set; } = string.Empty;

    public int? PublisherId { get; set; }

    public int? LanguageId { get; set; }

    [Range(1000, 9999, ErrorMessage = "Năm xuất bản không hợp lệ.")]
    public short? PublicationYear { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Số trang phải lớn hơn 0.")]
    public int? PageCount { get; set; }

    public IFormFile? CoverImageFile { get; set; }
}
