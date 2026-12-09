using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using SLib23T1080033.BusinessLayer;
using SLib23T1080033.Models.DTOs;
using SLib23T1080033.Models.Entities;
using SLib23T1080033.WebApp.Models;

namespace SLib23T1080033.WebApp.Controllers;

[Authorize(Roles = $"{WebUserRoles.Administrator},{WebUserRoles.Librarian},{WebUserRoles.Employee}")]
public class BookController(
    BookService bookService,
    BookCopyService bookCopyService,
    PublisherService publisherService,
    LanguageService languageService,
    CategoryService categoryService,
    AuthorService authorService,
    LocationService locationService,
    IWebHostEnvironment webHostEnvironment) : Controller
{
    private const long MaxCoverImageBytes = 5 * 1024 * 1024;
    private static readonly HashSet<string> AllowedCoverExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png", ".webp", ".jfif", ".gif"
    };
    [HttpGet]
    public async Task<IActionResult> Index(
        int? categoryId,
        int? publisherId,
        int? languageId,
        string? keyword,
        bool includeInactive = false,
        int page = 1,
        int pageSize = 10)
    {
        try
        {
            var result = await bookService.GetPageAsync(
                categoryId, publisherId, languageId, keyword, includeInactive, page, pageSize);

            await PopulateFilterDropdownsAsync(categoryId, publisherId, languageId);
            ViewBag.Keyword = keyword?.Trim();
            ViewBag.CategoryId = categoryId;
            ViewBag.PublisherId = publisherId;
            ViewBag.LanguageId = languageId;
            ViewBag.IncludeInactive = includeInactive;

            return View(result);
        }
        catch (Exception ex)
        {
            TempData["ErrorMessage"] = ex.Message;
            await PopulateFilterDropdownsAsync(categoryId, publisherId, languageId);
            ViewBag.Keyword = keyword?.Trim();
            ViewBag.CategoryId = categoryId;
            ViewBag.PublisherId = publisherId;
            ViewBag.LanguageId = languageId;
            ViewBag.IncludeInactive = includeInactive;

            return View(new BookPageDTO
            {
                Page = Math.Max(page, 1),
                PageSize = pageSize <= 0 ? 10 : Math.Min(pageSize, 100)
            });
        }
    }

    [HttpGet]
    public async Task<IActionResult> Details(
        int id,
        string? barcode = null,
        int? locationId = null,
        string? status = null,
        int page = 1,
        int pageSize = 10)
    {
        try
        {
            var book = await bookService.GetAsync(id);
            ViewBag.Copies = await bookCopyService.GetPageAsync(id, barcode, locationId, status, page, pageSize);
            ViewBag.Barcode = barcode?.Trim();
            ViewBag.LocationId = locationId;
            ViewBag.Status = status;
            await PopulateCopyLocationsAsync(locationId);
            return View(book);
        }
        catch (Exception ex)
        {
            TempData["ErrorMessage"] = ex.Message;
            return RedirectToAction(nameof(Index));
        }
    }

    [HttpGet]
    public async Task<IActionResult> CreateBook()
    {
        await PopulateBookFormDropdownsAsync();
        return View(new CreateBookViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateBook(CreateBookViewModel model, string saveAction = "saveAndEdit")
    {
        if (!ModelState.IsValid)
        {
            await PopulateBookFormDropdownsAsync(model.PublisherId, model.LanguageId, onlyActive: true);
            return View(model);
        }

        string? uploadedCoverPath = null;
        try
        {
            if (model.CoverImageFile is { Length: > 0 })
                uploadedCoverPath = await SaveCoverImageAsync(model.CoverImageFile);

            var newBookId = await bookService.AddBasicAsync(new Book
            {
                Title = model.Title,
                PublisherId = model.PublisherId,
                LanguageId = model.LanguageId,
                PublicationYear = model.PublicationYear,
                PageCount = model.PageCount,
                CoverImagePath = uploadedCoverPath
            });

            if (string.Equals(saveAction, "saveAndNew", StringComparison.OrdinalIgnoreCase))
            {
                TempData["SuccessMessage"] = $"Đã thêm đầu sách \"{model.Title.Trim()}\". Bạn có thể tiếp tục nhập sách mới.";
                return RedirectToAction(nameof(CreateBook));
            }

            TempData["SuccessMessage"] = "Đã tạo đầu sách cơ bản. Vui lòng bổ sung tác giả, phân loại và thông tin chi tiết.";
            return RedirectToAction(nameof(EditBook), new { id = newBookId });
        }
        catch (Exception ex)
        {
            TryDeleteUploadedCover(uploadedCoverPath);
            ModelState.AddModelError(string.Empty, ex.Message);
            await PopulateBookFormDropdownsAsync(model.PublisherId, model.LanguageId, onlyActive: true);
            return View(model);
        }
    }

    [HttpGet]
    public async Task<IActionResult> EditBook(int id)
    {
        try
        {
            var book = await bookService.GetAsync(id);
            var assignedAuthorIds = await bookService.GetAssignedAuthorIdsAsync(id);
            var assignedCategoryIds = await bookService.GetAssignedCategoryIdsAsync(id);

            var vm = new EditBookViewModel
            {
                BookId = book.BookId,
                Title = book.Title,
                Subtitle = book.Subtitle,
                ISBN = book.ISBN,
                PublisherId = book.PublisherId,
                LanguageId = book.LanguageId,
                PublicationYear = book.PublicationYear,
                Edition = book.Edition,
                PageCount = book.PageCount,
                Description = book.Description,
                CoverImagePath = book.CoverImagePath,
                IsActive = book.IsActive,
                AssignedAuthorIds = assignedAuthorIds.ToList(),
                AssignedCategoryIds = assignedCategoryIds.ToList()
            };

            await PopulateEditLookupsAsync(vm);
            return View(vm);
        }
        catch (Exception ex)
        {
            TempData["ErrorMessage"] = ex.Message;
            return RedirectToAction(nameof(Index));
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EditBook(int id, EditBookViewModel model)
    {
        if (id != model.BookId)
            return BadRequest();

        if (!ModelState.IsValid)
        {
            await PopulateEditLookupsAsync(model);
            return View(model);
        }

        var previousCoverPath = model.CoverImagePath;
        string? newCoverPath = null;
        try
        {
            if (model.CoverImageFile is { Length: > 0 })
                newCoverPath = await SaveCoverImageAsync(model.CoverImageFile);

            await bookService.UpdateFullAsync(
                id,
                new Book
                {
                    BookId = model.BookId,
                    Title = model.Title,
                    Subtitle = model.Subtitle,
                    ISBN = model.ISBN,
                    PublisherId = model.PublisherId,
                    LanguageId = model.LanguageId,
                    PublicationYear = model.PublicationYear,
                    Edition = model.Edition,
                    PageCount = model.PageCount,
                    Description = model.Description,
                    CoverImagePath = newCoverPath ?? previousCoverPath
                },
                model.AssignedAuthorIds,
                model.AssignedCategoryIds);

            if (newCoverPath is not null && !string.Equals(previousCoverPath, newCoverPath, StringComparison.OrdinalIgnoreCase))
                TryDeleteUploadedCover(previousCoverPath);

            TempData["SuccessMessage"] = "Cập nhật thông tin đầu sách thành công.";
            return RedirectToAction(nameof(Index));
        }
        catch (Exception ex)
        {
            TryDeleteUploadedCover(newCoverPath);
            ModelState.AddModelError(string.Empty, ex.Message);
            await PopulateEditLookupsAsync(model);
            return View(model);
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> QuickAddAuthor([FromForm] string authorName)
    {
        try
        {
            var author = await bookService.QuickAddAuthorAsync(authorName);
            return Json(new
            {
                success = true,
                authorId = author.AuthorId,
                authorName = author.AuthorName
            });
        }
        catch (Exception ex)
        {
            return BadRequest(new { success = false, message = ex.Message });
        }
    }

    [HttpGet]
    public async Task<IActionResult> DeleteBook(int id)
    {
        try
        {
            var book = await bookService.GetAsync(id);
            return View(book);
        }
        catch (Exception ex)
        {
            TempData["ErrorMessage"] = ex.Message;
            return RedirectToAction(nameof(Index));
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteBookConfirmed(int id)
    {
        try
        {
            await bookService.DeactivateAsync(id);
            TempData["SuccessMessage"] = "Đã ngừng hoạt động đầu sách (IsActive = false).";
        }
        catch (Exception ex)
        {
            TempData["ErrorMessage"] = ex.Message;
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RestoreBook(int id)
    {
        try
        {
            await bookService.RestoreAsync(id);
            TempData["SuccessMessage"] = "Đã khôi phục trạng thái hoạt động cho đầu sách.";
        }
        catch (Exception ex)
        {
            TempData["ErrorMessage"] = ex.Message;
        }

        return RedirectToAction(nameof(Index), new { includeInactive = true });
    }

    private async Task PopulateFilterDropdownsAsync(int? categoryId, int? publisherId, int? languageId)
    {
        var categories = (await categoryService.ListAsync()).OrderBy(c => c.CategoryName);
        var publishers = (await publisherService.ListAsync()).OrderBy(p => p.PublisherName);
        var languages = (await languageService.ListAsync()).OrderBy(l => l.LanguageName);

        ViewBag.Categories = new SelectList(categories, nameof(Category.CategoryId), nameof(Category.CategoryName), categoryId);
        ViewBag.Publishers = new SelectList(publishers, nameof(Publisher.PublisherId), nameof(Publisher.PublisherName), publisherId);
        ViewBag.Languages = new SelectList(languages, nameof(Language.LanguageId), nameof(Language.LanguageName), languageId);
    }

    private async Task PopulateBookFormDropdownsAsync(int? publisherId = null, int? languageId = null, bool onlyActive = true)
    {
        var publishers = (await publisherService.ListAsync())
            .Where(p => !onlyActive || p.IsActive || p.PublisherId == publisherId)
            .OrderBy(p => p.PublisherName);

        var languages = (await languageService.ListAsync())
            .Where(l => !onlyActive || l.IsActive || l.LanguageId == languageId)
            .OrderBy(l => l.LanguageName);

        ViewBag.Publishers = new SelectList(publishers, nameof(Publisher.PublisherId), nameof(Publisher.PublisherName), publisherId);
        ViewBag.Languages = new SelectList(languages, nameof(Language.LanguageId), nameof(Language.LanguageName), languageId);
    }

    private async Task PopulateEditLookupsAsync(EditBookViewModel vm)
    {
        await PopulateBookFormDropdownsAsync(vm.PublisherId, vm.LanguageId, onlyActive: true);

        var allAuthors = (await authorService.ListAsync()).ToList();
        var authorMap = allAuthors.ToDictionary(a => a.AuthorId);

        var assignedAuthorIdSet = new HashSet<int>(vm.AssignedAuthorIds);
        vm.AssignedAuthors = vm.AssignedAuthorIds
            .Where(authorMap.ContainsKey)
            .Distinct()
            .Select(id => authorMap[id])
            .ToList();

        vm.AvailableAuthors = allAuthors
            .Where(a => a.IsActive && !assignedAuthorIdSet.Contains(a.AuthorId))
            .OrderBy(a => a.AuthorName)
            .ToList();

        var allCategories = (await categoryService.ListAsync()).ToList();
        var categoryMap = allCategories.ToDictionary(c => c.CategoryId);

        var assignedCategoryIdSet = new HashSet<int>(vm.AssignedCategoryIds);
        vm.AssignedCategories = vm.AssignedCategoryIds
            .Where(categoryMap.ContainsKey)
            .Distinct()
            .Select(id => categoryMap[id])
            .OrderBy(c => c.CategoryName)
            .ToList();

        vm.AvailableCategories = allCategories
            .Where(c => c.IsActive && !assignedCategoryIdSet.Contains(c.CategoryId))
            .OrderBy(c => c.CategoryName)
            .ToList();
    }

    private async Task PopulateCopyLocationsAsync(int? selectedLocationId)
    {
        var allLocations = (await locationService.ListAsync())
            .OrderBy(l => l.LocationName)
            .ToList();

        static string FormatLocation(Location l)
        {
            var parts = new[] { l.Floor, l.Room, l.Shelf }
                .Where(p => !string.IsNullOrWhiteSpace(p))
                .ToArray();
            return parts.Length > 0 ? $"{l.LocationName} ({string.Join(" · ", parts)})" : l.LocationName;
        }

        ViewBag.Locations = new SelectList(
            allLocations.Select(l => new { l.LocationId, Display = FormatLocation(l) }),
            "LocationId", "Display", selectedLocationId);

        ViewBag.ActiveLocations = new SelectList(
            allLocations.Where(l => l.IsActive).Select(l => new { l.LocationId, Display = FormatLocation(l) }),
            "LocationId", "Display");
    }

    private async Task<string> SaveCoverImageAsync(IFormFile file)
    {
        if (file.Length > MaxCoverImageBytes)
            throw new ArgumentException("Ảnh bìa không được vượt quá 5 MB.");

        var ext = Path.GetExtension(file.FileName);
        if (string.IsNullOrWhiteSpace(ext) || !AllowedCoverExtensions.Contains(ext))
            throw new ArgumentException("Chỉ hỗ trợ ảnh định dạng JPG, JPEG, PNG, WEBP, JFIF hoặc GIF.");

        var folder = Path.Combine(webHostEnvironment.WebRootPath, "uploads", "books");
        Directory.CreateDirectory(folder);

        var fileName = $"{Guid.NewGuid():N}{ext.ToLowerInvariant()}";
        var physicalPath = Path.Combine(folder, fileName);

        await using var stream = new FileStream(physicalPath, FileMode.Create);
        await file.CopyToAsync(stream);

        return $"/uploads/books/{fileName}";
    }

    private void TryDeleteUploadedCover(string? webPath)
    {
        if (string.IsNullOrWhiteSpace(webPath) ||
            !webPath.StartsWith("/uploads/books/", StringComparison.OrdinalIgnoreCase) ||
            webPath.Equals("/uploads/books/hoangtube.jfif", StringComparison.OrdinalIgnoreCase))
            return;

        var fileName = Path.GetFileName(webPath);
        if (string.IsNullOrWhiteSpace(fileName))
            return;

        var physicalPath = Path.Combine(webHostEnvironment.WebRootPath, "uploads", "books", fileName);
        if (System.IO.File.Exists(physicalPath))
            System.IO.File.Delete(physicalPath);
    }
}
