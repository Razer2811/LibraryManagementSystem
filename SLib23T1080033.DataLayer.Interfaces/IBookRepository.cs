using SLib23T1080033.Models.DTOs;
using SLib23T1080033.Models.Entities;

namespace SLib23T1080033.DataLayer.Interfaces;

public interface IBookRepository
{
    Task<BookPageDTO> GetPageAsync(
        int? categoryId,
        int? publisherId,
        int? languageId,
        string? keyword,
        bool includeInactive,
        int page,
        int pageSize);

    Task<BookDTO?> GetAsync(int id);

    Task<IReadOnlyList<int>> GetAssignedAuthorIdsAsync(int bookId);

    Task<IReadOnlyList<int>> GetAssignedCategoryIdsAsync(int bookId);

    /// <summary>Thêm đầu sách mới và trả về BookId vừa được sinh ra.</summary>
    Task<int> AddAsync(Book book);

    /// <summary>Cập nhật đầy đủ thông tin đầu sách cùng danh sách tác giả và phân loại trong 1 transaction.</summary>
    Task<bool> UpdateAsync(Book book, IReadOnlyList<int> authorIds, IReadOnlyList<int> categoryIds);

    /// <summary>Đánh dấu trạng thái kích hoạt (IsActive = false là xóa mềm).</summary>
    Task<int> SetActiveAsync(int id, bool isActive);

    Task<bool> IsbnExistsAsync(string isbn, int? exceptBookId = null);

    /// <summary>Thêm nhanh một tác giả chỉ với tên và trả về đối tượng Author vừa tạo (hoặc đã tồn tại cùng tên).</summary>
    Task<Author> QuickAddAuthorAsync(string authorName);
}
