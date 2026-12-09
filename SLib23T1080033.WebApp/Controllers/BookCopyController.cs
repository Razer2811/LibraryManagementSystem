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
    public IActionResult Index(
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

        return RedirectToAction("Details", "Book", new { id = bookId, barcode, locationId, status, page, pageSize });
    }

    [HttpGet]
    public async Task<IActionResult> PrintBarcodes(int bookId, int? copyId = null)
    {
        if (bookId <= 0)
        {
            TempData["ErrorMessage"] = "Vui lòng chọn đầu sách để in mã vạch.";
            return RedirectToAction("Index", "Book");
        }

        try
        {
            var book = await bookService.GetAsync(bookId);
            IReadOnlyList<BookCopyDTO> copies;

            if (copyId.HasValue)
            {
                var copy = await bookCopyService.GetAsync(copyId.Value);
                if (copy.BookId != bookId)
                    return BadRequest();
                copies = [copy];
            }
            else
            {
                copies = await bookCopyService.ListByBookAsync(bookId);
            }

            ViewBag.Book = book;
            ViewBag.SingleCopyMode = copyId.HasValue;
            return View(copies);
        }
        catch (Exception ex)
        {
            TempData["ErrorMessage"] = ex.Message;
            return RedirectToAction("Details", "Book", new { id = bookId });
        }
    }

    [HttpGet]
    public async Task<IActionResult> CreateBookCopy(int bookId)
    {
        try
        {
            var defaultPrefix = BookCopyService.BuildDefaultBarcodePrefix(bookId);
            await PopulateCreateContextAsync(bookId, selectedLocationId: null, barcodePrefix: defaultPrefix, quantity: 1);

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
    public async Task<IActionResult> CreateBookCopy(
        BookCopy model,
        string barcodePrefix,
        int quantity = 1,
        string saveAction = "saveAndList")
    {
        if (!ModelState.IsValid)
        {
            await PopulateCreateContextAsync(model.BookId, model.LocationId, barcodePrefix, quantity);
            return View(model);
        }

        try
        {
            var createdBarcodes = await bookCopyService.AddBatchAsync(model, barcodePrefix, quantity);
            var summary = createdBarcodes.Count == 1
                ? $"Đã thêm bản sao \"{createdBarcodes[0]}\""
                : $"Đã thêm {createdBarcodes.Count} bản sao ({createdBarcodes[0]} → {createdBarcodes[^1]})";

            if (string.Equals(saveAction, "saveAndNew", StringComparison.OrdinalIgnoreCase))
            {
                TempData["SuccessMessage"] = $"{summary}. Tiếp tục nhập lô bản sao khác.";
                return RedirectToAction(nameof(CreateBookCopy), new { bookId = model.BookId });
            }

            TempData["SuccessMessage"] = $"{summary} thành công.";
            return RedirectToAction("Details", "Book", new { id = model.BookId });
        }
        catch (Exception ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            await PopulateCreateContextAsync(model.BookId, model.LocationId, barcodePrefix, quantity);
            return View(model);
        }
    }

    [HttpGet]
    public async Task<IActionResult> NextBarcodeSequence(string? prefix)
    {
        try
        {
            var normalized = BookCopyService.NormalizeAndValidatePrefix(prefix);
            var nextSeq = await bookCopyService.GetNextBarcodeSequenceAsync(normalized);
            return Json(new { valid = true, prefix = normalized, nextSequence = nextSeq });
        }
        catch (Exception ex)
        {
            return Json(new { valid = false, message = ex.Message });
        }
    }

    private async Task PopulateCreateContextAsync(int bookId, int? selectedLocationId, string? barcodePrefix, int quantity)
    {
        ViewBag.Book = await bookService.GetAsync(bookId);
        await PopulateLocationsAsync(selectedLocationId, onlyActive: true);

        var effectivePrefix = string.IsNullOrWhiteSpace(barcodePrefix)
            ? BookCopyService.BuildDefaultBarcodePrefix(bookId)
            : barcodePrefix.Trim();

        ViewBag.BarcodePrefix = effectivePrefix;
        try
        {
            ViewBag.NextSequence = await bookCopyService.GetNextBarcodeSequenceAsync(effectivePrefix);
        }
        catch
        {
            ViewBag.NextSequence = 1;
        }

        ViewBag.Quantity = Math.Clamp(quantity, 1, BookCopyService.MaxBatchQuantity);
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
            return RedirectToAction("Details", "Book", new { id = model.BookId });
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

        return RedirectToAction("Details", "Book", new { id = bookId });
    }

    /// <summary>Chuyển vị trí kệ hàng loạt cho các bản sao đã chọn.</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> BulkUpdateLocation(int bookId, int[] copyIds, int? locationId)
    {
        try
        {
            var movedCount = await bookCopyService.UpdateLocationsBatchAsync(bookId, copyIds, locationId);
            TempData["SuccessMessage"] = $"Đã chuyển vị trí lưu trữ cho {movedCount} bản sao.";
        }
        catch (Exception ex)
        {
            TempData["ErrorMessage"] = ex.Message;
        }

        return RedirectToAction("Details", "Book", new { id = bookId });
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

        return RedirectToAction("Details", "Book", new { id = bookId });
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

        return RedirectToAction("Details", "Book", new { id = bookId });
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

        return RedirectToAction("Details", "Book", new { id = bookId });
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
