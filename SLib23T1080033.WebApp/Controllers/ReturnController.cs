using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SLib23T1080033.BusinessLayer;
using SLib23T1080033.Models.Constant;

namespace SLib23T1080033.WebApp.Controllers;

[Authorize(Roles = $"{WebUserRoles.Administrator},{WebUserRoles.Librarian},{WebUserRoles.Employee}")]
public class ReturnController(LoanService loanService) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(
        string? tab = "borrowed",
        string? keyword = null,
        int page = 1,
        int pageSize = 15)
    {
        var normalizedTab = string.IsNullOrWhiteSpace(tab) ? "borrowed" : tab.Trim().ToLowerInvariant();
        var model = await loanService.GetReturnItemsPageAsync(normalizedTab, keyword, page, pageSize);

        // Nếu thủ thư quét chính xác 1 mã vạch đang mượn → tự động mở modal xác nhận trả nhanh
        int? autoOpenReturnItemId = null;
        if (!string.IsNullOrWhiteSpace(keyword) && normalizedTab is "borrowed" or "overdue")
        {
            var trimmedKey = keyword.Trim();
            var exactMatch = model.Items.FirstOrDefault(i =>
                i.IsBorrowed && string.Equals(i.Barcode, trimmedKey, StringComparison.OrdinalIgnoreCase));
            if (exactMatch is not null)
            {
                autoOpenReturnItemId = exactMatch.LoanItemId;
            }
        }

        ViewBag.Tab = normalizedTab;
        ViewBag.Keyword = keyword;
        ViewBag.AutoOpenReturnItemId = autoOpenReturnItemId;
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ReturnItem(
        int loanItemId,
        string returnCondition = DatabaseConstant.LOANITEMS_RETURNCONDITION_GOOD,
        string? notes = null,
        bool markWithdrawnIfDamaged = false,
        string? returnUrl = null)
    {
        try
        {
            var (_, newCopyStatus) = await loanService.ReturnItemAsync(
                loanItemId,
                returnCondition,
                notes,
                markWithdrawnIfDamaged);

            TempData["SuccessMessage"] = newCopyStatus == DatabaseConstant.BOOKCOPIES_COPYSTATUS_WITHDRAWN
                ? "Đã ghi nhận trả sách hư hỏng và chuyển bản sao sang trạng thái Ngừng lưu thông (chờ bảo trì)."
                : "Đã ghi nhận trả sách thành công và đưa bản sao về trạng thái Có sẵn.";
        }
        catch (Exception ex)
        {
            TempData["ErrorMessage"] = ex.Message;
        }

        if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
            return LocalRedirect(returnUrl);

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkLost(
        int loanItemId,
        string? notes = null,
        string? returnUrl = null)
    {
        try
        {
            await loanService.MarkItemLostAsync(loanItemId, notes);
            TempData["SuccessMessage"] = "Đã ghi nhận báo mất sách và cập nhật trạng thái bản sao.";
        }
        catch (Exception ex)
        {
            TempData["ErrorMessage"] = ex.Message;
        }

        if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
            return LocalRedirect(returnUrl);

        return RedirectToAction(nameof(Index));
    }
}
