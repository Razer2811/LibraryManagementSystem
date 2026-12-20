using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SLib23T1080033.BusinessLayer;
using SLib23T1080033.Models.Constant;
using SLib23T1080033.Models.DTOs;

namespace SLib23T1080033.WebApp.Controllers;

[Authorize(Roles = $"{WebUserRoles.Administrator},{WebUserRoles.Librarian},{WebUserRoles.Employee}")]
public class BorrowingController(LoanService loanService) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(
        string? status = null,
        string? keyword = null,
        bool onlyOverdue = false,
        int page = 1,
        int pageSize = 10)
    {
        var model = await loanService.GetPageAsync(status, keyword, onlyOverdue, page, pageSize);

        ViewBag.Status = status;
        ViewBag.Keyword = keyword;
        ViewBag.OnlyOverdue = onlyOverdue;
        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Create(int? memberId = null)
    {
        if (memberId.HasValue && memberId.Value > 0)
        {
            try
            {
                ViewBag.InitialMember = await loanService.GetMemberForBorrowAsync(memberId.Value);
            }
            catch
            {
                // Bỏ qua nếu memberId không tồn tại
            }
        }

        return View();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(CreateLoanRequestSlipDTO request, string submitAction = "save")
    {
        try
        {
            var userData = User.GetUserData();
            if (int.TryParse(userData?.UserId, out var employeeId) && employeeId > 0)
            {
                request.EmployeeId = employeeId;
            }

            var (loanRequestId, requestCode) = await loanService.CreateLoanRequestAsync(request);
            TempData["SuccessMessage"] =
                $"Đã lập phiếu tạm {requestCode} ({request.BookIds.Distinct().Count()} đầu sách). Hãy hướng dẫn độc giả đến vị trí kệ để lấy sách, sau đó quét mã vạch chốt phiếu mượn.";

            if (string.Equals(submitAction, "saveAndPrint", StringComparison.OrdinalIgnoreCase))
            {
                return RedirectToAction(nameof(PrintRequest), new { id = loanRequestId });
            }

            return RedirectToAction(nameof(ConfirmRequest), new { id = loanRequestId });
        }
        catch (Exception ex)
        {
            TempData["ErrorMessage"] = ex.Message;

            if (request.MemberId > 0)
            {
                try
                {
                    ViewBag.InitialMember = await loanService.GetMemberForBorrowAsync(request.MemberId);
                }
                catch
                {
                    // Bỏ qua
                }
            }

            ViewBag.Notes = request.Notes;
            return View();
        }
    }

    [HttpGet]
    public async Task<IActionResult> Requests(
        string? status = "Pending",
        string? keyword = null,
        int page = 1,
        int pageSize = 10)
    {
        // "all" để xem tất cả trạng thái phiếu tạm
        var filterStatus = string.Equals(status, "all", StringComparison.OrdinalIgnoreCase)
            ? null
            : status;

        var model = await loanService.GetLoanRequestsPageAsync(filterStatus, keyword, page, pageSize);

        // Nếu thủ thư quét chính xác mã phiếu tạm (PT...) đang chờ lấy → mở thẳng màn hình quét mã vạch chốt phiếu
        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var trimmed = keyword.Trim();
            var exactPending = model.Items.FirstOrDefault(r =>
                r.IsPending && string.Equals(r.RequestCode, trimmed, StringComparison.OrdinalIgnoreCase));
            if (exactPending is not null)
            {
                return RedirectToAction(nameof(ConfirmRequest), new { id = exactPending.LoanRequestId });
            }
        }

        ViewBag.Status = string.IsNullOrWhiteSpace(status) ? "all" : status;
        ViewBag.Keyword = keyword;
        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> ConfirmRequest(int id)
    {
        try
        {
            var detail = await loanService.GetLoanRequestDetailAsync(id);
            return View(detail);
        }
        catch (Exception ex)
        {
            TempData["ErrorMessage"] = ex.Message;
            return RedirectToAction(nameof(Requests));
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ConfirmRequest(ConfirmLoanFromRequestDTO request, string submitAction = "save")
    {
        try
        {
            var userData = User.GetUserData();
            if (int.TryParse(userData?.UserId, out var employeeId) && employeeId > 0)
            {
                request.EmployeeId = employeeId;
            }

            var (loanId, loanCode) = await loanService.ConfirmLoanFromRequestAsync(request);
            TempData["SuccessMessage"] =
                $"Đã xác nhận quét mã vạch và lập phiếu mượn chính thức {loanCode} thành công ({request.Items.Count} bản sao sách).";

            if (string.Equals(submitAction, "saveAndPrint", StringComparison.OrdinalIgnoreCase))
            {
                return RedirectToAction(nameof(Print), new { id = loanId });
            }

            return RedirectToAction(nameof(Details), new { id = loanId });
        }
        catch (Exception ex)
        {
            TempData["ErrorMessage"] = ex.Message;
            return RedirectToAction(nameof(ConfirmRequest), new { id = request.LoanRequestId });
        }
    }

    [HttpGet]
    public async Task<IActionResult> PrintRequest(int id)
    {
        try
        {
            var detail = await loanService.GetLoanRequestDetailAsync(id);
            return View(detail);
        }
        catch (Exception ex)
        {
            TempData["ErrorMessage"] = ex.Message;
            return RedirectToAction(nameof(Requests));
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CancelRequest(int id, string? reason = null)
    {
        try
        {
            await loanService.CancelLoanRequestAsync(id, reason);
            TempData["SuccessMessage"] = "Đã hủy phiếu tạm thành công.";
        }
        catch (Exception ex)
        {
            TempData["ErrorMessage"] = ex.Message;
        }

        return RedirectToAction(nameof(ConfirmRequest), new { id });
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id)
    {
        try
        {
            var detail = await loanService.GetDetailAsync(id);
            return View(detail);
        }
        catch (Exception ex)
        {
            TempData["ErrorMessage"] = ex.Message;
            return RedirectToAction(nameof(Index));
        }
    }

    [HttpGet]
    public async Task<IActionResult> Print(int id)
    {
        try
        {
            var detail = await loanService.GetDetailAsync(id);
            return View(detail);
        }
        catch (Exception ex)
        {
            TempData["ErrorMessage"] = ex.Message;
            return RedirectToAction(nameof(Index));
        }
    }

    [HttpGet]
    public async Task<IActionResult> PrintList(
        string? status = null,
        string? keyword = null,
        bool onlyOverdue = false)
    {
        var loans = await loanService.ListForPrintAsync(status, keyword, onlyOverdue);
        ViewBag.Status = status;
        ViewBag.Keyword = keyword;
        ViewBag.OnlyOverdue = onlyOverdue;
        ViewBag.PrintedBy = User.GetUserData()?.DisplayName ?? User.Identity?.Name ?? "Thủ thư";
        return View(loans);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ReturnAll(
        int id,
        string returnCondition = DatabaseConstant.LOANITEMS_RETURNCONDITION_GOOD,
        string? notes = null)
    {
        try
        {
            var returnedCount = await loanService.ReturnAllItemsInLoanAsync(id, returnCondition, notes);
            TempData["SuccessMessage"] = $"Đã ghi nhận trả đầy đủ {returnedCount} bản sao còn lại và hoàn tất phiếu mượn.";
        }
        catch (Exception ex)
        {
            TempData["ErrorMessage"] = ex.Message;
        }

        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RenewItem(
        int loanItemId,
        string? notes = null,
        string? returnUrl = null)
    {
        int? loanId = null;
        try
        {
            var result = await loanService.RenewItemAsync(loanItemId, notes);
            loanId = result.LoanId;
            TempData["SuccessMessage"] =
                $"Đã gia hạn thành công (lần {result.NewRenewalCount}/{result.MaxRenewals}). Hạn trả mới: {result.NewDueAt:dd/MM/yyyy}.";
        }
        catch (Exception ex)
        {
            TempData["ErrorMessage"] = ex.Message;
        }

        if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
            return LocalRedirect(returnUrl);

        return loanId.HasValue
            ? RedirectToAction(nameof(Details), new { id = loanId.Value })
            : RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancel(int id, string? reason = null)
    {
        try
        {
            await loanService.CancelLoanAsync(id, reason);
            TempData["SuccessMessage"] = "Đã hủy phiếu mượn và giải phóng toàn bộ bản sao sách về trạng thái Có sẵn.";
        }
        catch (Exception ex)
        {
            TempData["ErrorMessage"] = ex.Message;
        }

        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpGet]
    public async Task<IActionResult> SearchMembers(string? keyword)
    {
        if (string.IsNullOrWhiteSpace(keyword))
            return Json(Array.Empty<MemberBorrowLookupDTO>());

        var members = await loanService.SearchMembersForBorrowAsync(keyword, limit: 12);
        return Json(members);
    }

    [HttpGet]
    public async Task<IActionResult> LookupBookCopy(string? barcode)
    {
        try
        {
            var copy = await loanService.LookupBookCopyByBarcodeAsync(barcode);
            return Json(new { ok = true, copy });
        }
        catch (Exception ex)
        {
            return Json(new { ok = false, message = ex.Message });
        }
    }

    [HttpGet]
    public async Task<IActionResult> SearchAvailableBooks(string? keyword)
    {
        if (string.IsNullOrWhiteSpace(keyword))
            return Json(Array.Empty<BookBorrowLookupDTO>());

        var books = await loanService.SearchAvailableBooksForRequestAsync(keyword, limit: 15);
        return Json(books);
    }

    [HttpGet]
    public async Task<IActionResult> LookupBookCopyForRequest(int loanRequestId, string? barcode)
    {
        try
        {
            var (requestItem, copy) = await loanService.LookupBookCopyForRequestAsync(loanRequestId, barcode);
            return Json(new
            {
                ok = true,
                loanRequestItemId = requestItem.LoanRequestItemId,
                copy
            });
        }
        catch (Exception ex)
        {
            return Json(new { ok = false, message = ex.Message });
        }
    }

    [HttpGet]
    public async Task<IActionResult> SearchAvailableCopies(string? keyword)
    {
        var copies = await loanService.SearchAvailableBookCopiesAsync(keyword, limit: 20);
        return Json(copies);
    }
}
