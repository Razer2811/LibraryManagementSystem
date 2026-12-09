using System.ComponentModel.DataAnnotations;
using SLib23T1080033.Models.Entities;

namespace SLib23T1080033.WebApp.Models;

/// <summary>
/// ViewModel cho màn hình cập nhật đầy đủ đầu sách, kèm 2 danh sách tác giả và 2 danh sách phân loại.
/// </summary>
public class EditBookViewModel
{
    public int BookId { get; set; }

    [Required(ErrorMessage = "Tên sách không được để trống.")]
    [StringLength(300, ErrorMessage = "Tên sách không được vượt quá 300 ký tự.")]
    public string Title { get; set; } = string.Empty;

    [StringLength(300, ErrorMessage = "Tên phụ không được vượt quá 300 ký tự.")]
    public string? Subtitle { get; set; }

    [StringLength(20, ErrorMessage = "Mã ISBN không được vượt quá 20 ký tự.")]
    public string? ISBN { get; set; }

    public int? PublisherId { get; set; }

    public int? LanguageId { get; set; }

    [Range(1000, 9999, ErrorMessage = "Năm xuất bản không hợp lệ.")]
    public short? PublicationYear { get; set; }

    [StringLength(50, ErrorMessage = "Ấn bản không được vượt quá 50 ký tự.")]
    public string? Edition { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Số trang phải lớn hơn 0.")]
    public int? PageCount { get; set; }

    public string? Description { get; set; }

    [StringLength(500, ErrorMessage = "Đường dẫn ảnh bìa không được vượt quá 500 ký tự.")]
    public string? CoverImagePath { get; set; }

    public IFormFile? CoverImageFile { get; set; }

    public bool IsActive { get; set; }

    public List<int> AssignedAuthorIds { get; set; } = [];
    public List<int> AssignedCategoryIds { get; set; } = [];

    public List<Author> AssignedAuthors { get; set; } = [];
    public List<Author> AvailableAuthors { get; set; } = [];

    public List<Category> AssignedCategories { get; set; } = [];
    public List<Category> AvailableCategories { get; set; } = [];
}
