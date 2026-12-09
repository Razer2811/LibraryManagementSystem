using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using SLib23T1080033.BusinessLayer;
using SLib23T1080033.Models.Constant;
using SLib23T1080033.Models.DTOs;
using SLib23T1080033.Models.Entities;

namespace SLib23T1080033.WebApp.Controllers;

[Authorize(Roles = $"{WebUserRoles.Administrator},{WebUserRoles.Librarian},{WebUserRoles.Employee}")]
public class BookCopyController(
    BookCopyService bookCopyService,
    BookService bookService,
    LocationService locationService) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(
        int bookId,
        string? barcode,
        int? locationId,
        string? status,
        int page = 1,
        int pageSize = 10)
    {
        if (bookId <= 0)
        {
            TempData["ErrorMessage"] = "Vui lòng chọn một đầu sách để quản lý bản sao.";
            return RedirectToAction("Index", "Book");
        }

        try
        {
            var book = await bookService.GetAsync(bookId);
            var copies = await bookCopyService.GetPageAsync(bookId, barcode, locationId, status, page, pageSize);

            ViewBag.Book = book;
            ViewBag.Barcode = barcode?.Trim();
            ViewBag.LocationId = locationId;
            ViewBag.Status = status;
            await PopulateLocationsAsync(locationId, onlyActive: false);

            return View(copies);
        }
        catch (Exception ex)
        {
            TempData["ErrorMessage"] = ex.Message;
            return RedirectToAction("Index", "Book");
        }
    }

    [HttpGet]
    public async Task<IActionResult> CreateBookCopy(int bookId)
    {
        try
        {
            var book = await bookService.GetAsync(bookId);
            ViewBag.Book = book;
            await PopulateLocationsAsync(onlyActive: true);

            return View(new BookCopy
            {
                BookId = bookId,
                AcquisitionDate = DateTime.Today,
                CopyCondition = DatabaseConstant.BOOKCOPIES_COPYCONDITION_GOOD,
                CopyStatus = DatabaseConstant.BOOKCOPIES_COPYSTATUS_AVAILABLE
            });
        }
        catch (Exception ex)
        {
            TempData["ErrorMessage"] = ex.Message;
            return RedirectToAction("Index", "Book");
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateBookCopy(BookCopy model, string saveAction = "saveAndList")
    {
        if (!ModelState.IsValid)
        {
            ViewBag.Book = await bookService.GetAsync(model.BookId);
            await PopulateLocationsAsync(model.LocationId, onlyActive: true);
            return View(model);
        }

        try
        {
            await bookCopyService.AddAsync(model);

            if (string.Equals(saveAction, "saveAndNew", StringComparison.OrdinalIgnoreCase))
            {
                TempData["SuccessMessage"] = $"Đã thêm bản sao \"{model.Barcode.Trim()}\". Tiếp tục nhập bản sao khác.";
                return RedirectToAction(nameof(CreateBookCopy), new { bookId = model.BookId });
            }

            TempData["SuccessMessage"] = $"Đã thêm bản sao \"{model.Barcode.Trim()}\" thành công.";
            return RedirectToAction(nameof(Index), new { bookId = model.BookId });
        }
        catch (Exception ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            ViewBag.Book = await bookService.GetAsync(model.BookId);
            await PopulateLocationsAsync(model.LocationId, onlyActive: true);
            return View(model);
        }
    }

    /// <summary>
    /// LOẠI UPDATE 1: Màn hình sửa thông tin hành chính / nhập kho của bản sao (không sửa trực tiếp CopyStatus).
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> EditBookCopy(int id)
    {
        try
        {
            var copy = await bookCopyService.GetAsync(id);
            ViewBag.Book = await bookService.GetAsync(copy.BookId);
            await PopulateLocationsAsync(copy.LocationId, onlyActive: true);
            return View(copy);
        }
        catch (Exception ex)
        {
            TempData["ErrorMessage"] = ex.Message;
            return RedirectToAction("Index", "Book");
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EditBookCopy(int id, BookCopyDTO model)
    {
        if (id != model.BookCopyId)
            return BadRequest();

        if (!ModelState.IsValid)
        {
            var current = await bookCopyService.GetAsync(id);
            model.CopyCondition = current.CopyCondition;
            model.CopyStatus = current.CopyStatus;
            ViewBag.Book = await bookService.GetAsync(current.BookId);
            await PopulateLocationsAsync(model.LocationId, onlyActive: true);
            return View(model);
        }

        try
        {
            await bookCopyService.UpdateInfoAsync(id, model);
            TempData["SuccessMessage"] = "Cập nhật thông tin hành chính của bản sao thành công.";
            return RedirectToAction(nameof(Index), new { bookId = model.BookId });
        }
        catch (Exception ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            var current = await bookCopyService.GetAsync(id);
            model.CopyCondition = current.CopyCondition;
            model.CopyStatus = current.CopyStatus;
            ViewBag.Book = await bookService.GetAsync(current.BookId);
            await PopulateLocationsAsync(model.LocationId, onlyActive: true);
            return View(model);
        }
    }

    /// <summary>LOẠI UPDATE 2: Chuyển vị trí kệ lưu trữ.</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateLocation(int id, int bookId, int? locationId)
    {
        try
        {
            await bookCopyService.UpdateLocationAsync(id, locationId);
            TempData["SuccessMessage"] = "Đã cập nhật vị trí lưu trữ cho bản sao.";
        }
        catch (Exception ex)
        {
            TempData["ErrorMessage"] = ex.Message;
        }

        return RedirectToAction(nameof(Index), new { bookId });
    }

    /// <summary>LOẠI UPDATE 3: Đánh giá / cập nhật tình trạng vật lý.</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateCondition(int id, int bookId, string copyCondition, string? notes)
    {
        try
        {
            await bookCopyService.UpdateConditionAsync(id, copyCondition, notes);
            TempData["SuccessMessage"] = "Đã cập nhật tình trạng vật lý của bản sao.";
        }
        catch (Exception ex)
        {
            TempData["ErrorMessage"] = ex.Message;
        }

        return RedirectToAction(nameof(Index), new { bookId });
    }

    /// <summary>LOẠI UPDATE 4: Thay đổi trạng thái lưu thông thủ công có kiểm soát.</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateStatus(int id, int bookId, string newStatus, string? notes)
    {
        try
        {
            await bookCopyService.UpdateStatusAsync(id, newStatus, notes);
            TempData["SuccessMessage"] = "Đã cập nhật trạng thái lưu thông cho bản sao.";
        }
        catch (Exception ex)
        {
            TempData["ErrorMessage"] = ex.Message;
        }

        return RedirectToAction(nameof(Index), new { bookId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteBookCopy(int id, int bookId)
    {
        try
        {
            await bookCopyService.DeleteAsync(id);
            TempData["SuccessMessage"] = "Đã xóa bản sao sách khỏi kho.";
        }
        catch (Exception ex)
        {
            TempData["ErrorMessage"] = ex.Message;
        }

        return RedirectToAction(nameof(Index), new { bookId });
    }

    private async Task PopulateLocationsAsync(int? selectedLocationId = null, bool onlyActive = true)
    {
        var allLocations = (await locationService.ListAsync())
            .OrderBy(l => l.LocationName)
            .ToList();

        var locations = allLocations
            .Where(l => !onlyActive || l.IsActive || l.LocationId == selectedLocationId)
            .Select(l => new
            {
                l.LocationId,
                Display = FormatLocation(l)
            })
            .ToList();

        var activeLocations = allLocations
            .Where(l => l.IsActive)
            .Select(l => new
            {
                l.LocationId,
                Display = FormatLocation(l)
            })
            .ToList();

        ViewBag.Locations = new SelectList(locations, "LocationId", "Display", selectedLocationId);
        ViewBag.ActiveLocations = new SelectList(activeLocations, "LocationId", "Display");
    }

    private static string FormatLocation(Location l)
    {
        var parts = new[] { l.Floor, l.Room, l.Shelf }
            .Where(p => !string.IsNullOrWhiteSpace(p))
            .ToArray();

        return parts.Length > 0
            ? $"{l.LocationName} ({string.Join(" · ", parts)})"
            : l.LocationName;
    }
}
