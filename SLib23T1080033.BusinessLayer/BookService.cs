using SLib23T1080033.DataLayer.Interfaces;
using SLib23T1080033.Models.DTOs;
using SLib23T1080033.Models.Entities;

namespace SLib23T1080033.BusinessLayer;

/// <summary>
/// Lớp xử lý nghiệp vụ quản lý Đầu sách (Book), quan hệ Tác giả và Phân loại.
/// </summary>
public class BookService
{
    private const int DefaultPageSize = 10;
    private const int MaximumPageSize = 100;

    private readonly IBookRepository _bookRepository;
    private readonly IPublisherRepository _publisherRepository;
    private readonly ILanguageRepository _languageRepository;
    private readonly IAuthorRepository _authorRepository;
    private readonly ICategoryRepository _categoryRepository;

    public BookService(
        IBookRepository bookRepository,
        IPublisherRepository publisherRepository,
        ILanguageRepository languageRepository,
        IAuthorRepository authorRepository,
        ICategoryRepository categoryRepository)
    {
        _bookRepository = bookRepository ?? throw new ArgumentNullException(nameof(bookRepository));
        _publisherRepository = publisherRepository ?? throw new ArgumentNullException(nameof(publisherRepository));
        _languageRepository = languageRepository ?? throw new ArgumentNullException(nameof(languageRepository));
        _authorRepository = authorRepository ?? throw new ArgumentNullException(nameof(authorRepository));
        _categoryRepository = categoryRepository ?? throw new ArgumentNullException(nameof(categoryRepository));
    }

    public async Task<BookPageDTO> GetPageAsync(
        int? categoryId,
        int? publisherId,
        int? languageId,
        string? keyword,
        bool includeInactive = false,
        int page = 1,
        int pageSize = DefaultPageSize)
    {
        if (categoryId.HasValue && categoryId <= 0)
            throw new ArgumentException("Phân loại sách không hợp lệ.");

        if (publisherId.HasValue && publisherId <= 0)
            throw new ArgumentException("Nhà xuất bản không hợp lệ.");

        if (languageId.HasValue && languageId <= 0)
            throw new ArgumentException("Ngôn ngữ không hợp lệ.");

        page = Math.Max(page, 1);
        pageSize = pageSize <= 0 ? DefaultPageSize : Math.Min(pageSize, MaximumPageSize);

        return await _bookRepository.GetPageAsync(
            categoryId,
            publisherId,
            languageId,
            NormalizeOptional(keyword),
            includeInactive,
            page,
            pageSize);
    }

    public async Task<BookDTO> GetAsync(int id)
    {
        ValidateId(id);

        return await _bookRepository.GetAsync(id)
            ?? throw new KeyNotFoundException("Không tìm thấy đầu sách.");
    }

    public async Task<IReadOnlyList<int>> GetAssignedAuthorIdsAsync(int bookId)
    {
        ValidateId(bookId);
        return await _bookRepository.GetAssignedAuthorIdsAsync(bookId);
    }

    public async Task<IReadOnlyList<int>> GetAssignedCategoryIdsAsync(int bookId)
    {
        ValidateId(bookId);
        return await _bookRepository.GetAssignedCategoryIdsAsync(bookId);
    }

    /// <summary>
    /// Thêm mới đầu sách với thông tin cơ bản (Tên sách, NXB, Ngôn ngữ, Năm xuất bản, Số trang).
    /// Trả về BookId mới để hỗ trợ luồng "Lưu và tiếp tục cập nhật".
    /// </summary>
    public async Task<int> AddBasicAsync(Book book)
    {
        ArgumentNullException.ThrowIfNull(book);

        ValidateBasicFields(book);
        if (book.CoverImagePath?.Trim().Length > 500)
            throw new ArgumentException("Đường dẫn ảnh bìa không được vượt quá 500 ký tự.");
        await ValidatePublisherAsync(book.PublisherId);
        await ValidateLanguageAsync(book.LanguageId);

        var newBook = new Book
        {
            Title = book.Title.Trim(),
            PublisherId = book.PublisherId,
            LanguageId = book.LanguageId,
            PublicationYear = book.PublicationYear,
            PageCount = book.PageCount,
            CoverImagePath = NormalizeOptional(book.CoverImagePath),
            IsActive = true,
            CreatedAt = DateTime.Now,
            UpdatedAt = null
        };

        var createdId = await _bookRepository.AddAsync(newBook);
        if (createdId <= 0)
            throw new InvalidOperationException("Không thể thêm đầu sách mới.");

        return createdId;
    }

    /// <summary>
    /// Cập nhật đầy đủ thông tin thư mục của đầu sách kèm danh sách tác giả và phân loại.
    /// </summary>
    public async Task UpdateFullAsync(
        int id,
        Book submitted,
        IEnumerable<int>? authorIds,
        IEnumerable<int>? categoryIds)
    {
        ValidateId(id);
        ArgumentNullException.ThrowIfNull(submitted);

        var existing = await _bookRepository.GetAsync(id)
            ?? throw new KeyNotFoundException("Không tìm thấy đầu sách cần cập nhật.");

        ValidateBasicFields(submitted);
        ValidateExtendedFields(submitted);

        var publisherChanged = existing.PublisherId != submitted.PublisherId;
        await ValidatePublisherAsync(submitted.PublisherId, allowInactive: !publisherChanged);

        var languageChanged = existing.LanguageId != submitted.LanguageId;
        await ValidateLanguageAsync(submitted.LanguageId, allowInactive: !languageChanged);

        var normalizedIsbn = NormalizeOptional(submitted.ISBN);
        if (normalizedIsbn is not null && await _bookRepository.IsbnExistsAsync(normalizedIsbn, id))
            throw new InvalidOperationException("Mã ISBN đã tồn tại ở một đầu sách khác.");

        var distinctAuthorIds = (authorIds ?? [])
            .Where(a => a > 0)
            .Distinct()
            .ToList();

        foreach (var authorId in distinctAuthorIds)
        {
            if (await _authorRepository.GetAsync(authorId) is null)
                throw new ArgumentException($"Tác giả có mã {authorId} không tồn tại.");
        }

        var distinctCategoryIds = (categoryIds ?? [])
            .Where(c => c > 0)
            .Distinct()
            .ToList();

        foreach (var categoryId in distinctCategoryIds)
        {
            if (await _categoryRepository.GetAsync(categoryId) is null)
                throw new ArgumentException($"Phân loại có mã {categoryId} không tồn tại.");
        }

        existing.Title = submitted.Title.Trim();
        existing.Subtitle = NormalizeOptional(submitted.Subtitle);
        existing.ISBN = normalizedIsbn;
        existing.PublisherId = submitted.PublisherId;
        existing.LanguageId = submitted.LanguageId;
        existing.PublicationYear = submitted.PublicationYear;
        existing.Edition = NormalizeOptional(submitted.Edition);
        existing.PageCount = submitted.PageCount;
        existing.Description = NormalizeOptional(submitted.Description);
        existing.CoverImagePath = NormalizeOptional(submitted.CoverImagePath);
        existing.UpdatedAt = DateTime.Now;

        var updated = await _bookRepository.UpdateAsync(existing, distinctAuthorIds, distinctCategoryIds);
        if (!updated)
            throw new InvalidOperationException("Không thể cập nhật thông tin đầu sách.");
    }

    /// <summary>
    /// Thêm nhanh tác giả chỉ từ tên trong màn hình cập nhật đầu sách.
    /// </summary>
    public async Task<Author> QuickAddAuthorAsync(string authorName)
    {
        if (string.IsNullOrWhiteSpace(authorName))
            throw new ArgumentException("Tên tác giả không được để trống.");

        var normalized = authorName.Trim();
        if (normalized.Length > 200)
            throw new ArgumentException("Tên tác giả không được vượt quá 200 ký tự.");

        return await _bookRepository.QuickAddAuthorAsync(normalized);
    }

    /// <summary>
    /// Xóa mềm đầu sách: đánh dấu IsActive = false thay vì xóa vật lý để bảo toàn lịch sử bản sao và mượn trả.
    /// </summary>
    public async Task DeactivateAsync(int id)
    {
        ValidateId(id);
        var book = await GetAsync(id);

        if (!book.IsActive)
            throw new InvalidOperationException("Đầu sách này đã ở trạng thái ngừng hoạt động.");

        if (await _bookRepository.SetActiveAsync(id, false) == 0)
            throw new InvalidOperationException("Không thể ngừng hoạt động đầu sách.");
    }

    /// <summary>
    /// Khôi phục đầu sách đã ngừng hoạt động (IsActive = true).
    /// </summary>
    public async Task RestoreAsync(int id)
    {
        ValidateId(id);
        var book = await GetAsync(id);

        if (book.IsActive)
            throw new InvalidOperationException("Đầu sách này đang hoạt động.");

        if (await _bookRepository.SetActiveAsync(id, true) == 0)
            throw new InvalidOperationException("Không thể khôi phục đầu sách.");
    }

    private async Task ValidatePublisherAsync(int? publisherId, bool allowInactive = false)
    {
        if (!publisherId.HasValue)
            return;

        if (publisherId <= 0)
            throw new ArgumentException("Nhà xuất bản không hợp lệ.");

        var publisher = await _publisherRepository.GetAsync(publisherId.Value)
            ?? throw new ArgumentException("Nhà xuất bản không tồn tại.");

        if (!publisher.IsActive && !allowInactive)
            throw new ArgumentException("Không thể chọn nhà xuất bản đã ngừng hoạt động.");
    }

    private async Task ValidateLanguageAsync(int? languageId, bool allowInactive = false)
    {
        if (!languageId.HasValue)
            return;

        if (languageId <= 0)
            throw new ArgumentException("Ngôn ngữ không hợp lệ.");

        var language = await _languageRepository.GetAsync(languageId.Value)
            ?? throw new ArgumentException("Ngôn ngữ không tồn tại.");

        if (!language.IsActive && !allowInactive)
            throw new ArgumentException("Không thể chọn ngôn ngữ đã ngừng hoạt động.");
    }

    private static void ValidateBasicFields(Book book)
    {
        if (string.IsNullOrWhiteSpace(book.Title))
            throw new ArgumentException("Tên sách không được để trống.");

        if (book.Title.Trim().Length > 300)
            throw new ArgumentException("Tên sách không được vượt quá 300 ký tự.");

        var maxYear = (short)(DateTime.Today.Year + 1);
        if (book.PublicationYear.HasValue && (book.PublicationYear < 1000 || book.PublicationYear > maxYear))
            throw new ArgumentException($"Năm xuất bản phải nằm trong khoảng 1000 đến {maxYear}.");

        if (book.PageCount.HasValue && book.PageCount <= 0)
            throw new ArgumentException("Số trang phải lớn hơn 0.");
    }

    private static void ValidateExtendedFields(Book book)
    {
        if (book.Subtitle?.Trim().Length > 300)
            throw new ArgumentException("Tên phụ không được vượt quá 300 ký tự.");

        if (book.ISBN?.Trim().Length > 20)
            throw new ArgumentException("Mã ISBN không được vượt quá 20 ký tự.");

        if (book.Edition?.Trim().Length > 50)
            throw new ArgumentException("Ấn bản không được vượt quá 50 ký tự.");

        if (book.CoverImagePath?.Trim().Length > 500)
            throw new ArgumentException("Đường dẫn ảnh bìa không được vượt quá 500 ký tự.");
    }

    private static string? NormalizeOptional(string? value)
        => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static void ValidateId(int id)
    {
        if (id <= 0)
            throw new ArgumentException("Mã đầu sách không hợp lệ.");
    }
}
