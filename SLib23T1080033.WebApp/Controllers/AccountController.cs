using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SLib23T1080033.BusinessLayer;
using SLib23T1080033.DataLayer.Interfaces;
using SLib23T1080033.Models.Entities;
using SLib23T1080033.WebApp.Application;
using SLib23T1080033.WebApp.Models;

namespace SLib23T1080033.WebApp.Controllers;

[Authorize]
public class AccountController(
    IAccountRepository accountRepository,
    EmployeeService employeeService,
    IFileStorageService fileStorageService) : Controller
{
    [AllowAnonymous]
    [HttpGet]
    public IActionResult Login(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true)
            return RedirectToLocal(returnUrl);

        return View(new LoginViewModel { ReturnUrl = returnUrl });
    }

    [AllowAnonymous]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        if (!ModelState.IsValid)
            return View(model);

        var account = await accountRepository.GetLoginAccountAsync(model.Email.Trim());
        if (account is null
            || !account.IsWorking
            || account.Password is null
            || !string.Equals(account.Password, model.Password, StringComparison.Ordinal))
        {
            ModelState.AddModelError(string.Empty, "Email hoặc mật khẩu không chính xác.");
            return View(model);
        }

        if (account.Roles.Count == 0)
        {
            ModelState.AddModelError(string.Empty, "Email hoặc mật khẩu không chính xác.");
            return View(model);
        }

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, account.EmployeeId.ToString()),
            new(nameof(WebUserData.UserId), account.EmployeeId.ToString()),
            new(nameof(WebUserData.UserName), account.Email),
            new(nameof(WebUserData.DisplayName), $"{account.LastName} {account.FirstName}"),
            new(nameof(WebUserData.Email), account.Email),
            new(nameof(WebUserData.AvatarPath), account.AvatarPath ?? string.Empty),
            new(ClaimTypes.Name, account.Email),
            new(ClaimTypes.Email, account.Email)
        };
        claims.AddRange(account.Roles.Select(role => new Claim(ClaimTypes.Role, role)));

        var identity = new ClaimsIdentity(
            claims, Microsoft.AspNetCore.Authentication.Cookies.CookieAuthenticationDefaults.AuthenticationScheme);
        var principal = new ClaimsPrincipal(identity);

        await HttpContext.SignInAsync(
            principal,
            new AuthenticationProperties { IsPersistent = model.RememberMe });

        return RedirectToLocal(model.ReturnUrl);
    }

    [HttpGet]
    public async Task<IActionResult> Profile()
    {
        var userData = User.GetUserData();
        if (userData is null || !int.TryParse(userData.UserId, out var employeeId))
            return RedirectToAction(nameof(Login));

        try
        {
            var employee = await employeeService.GetAsync(employeeId);
            return View(new ProfileViewModel
            {
                EmployeeId = employee.EmployeeId,
                FullName = $"{employee.LastName} {employee.FirstName}".Trim(),
                Email = employee.Email,
                Phone = employee.Phone,
                Address = employee.Address,
                DateOfBirth = employee.DateOfBirth,
                AvatarPath = employee.AvatarPath,
                Roles = userData.Roles ?? []
            });
        }
        catch (Exception ex)
        {
            TempData["ErrorMessage"] = ex.Message;
            return RedirectToAction("Index", "Home");
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateAvatar(IFormFile? avatarFile, bool removeAvatar = false)
    {
        var userData = User.GetUserData();
        if (userData is null || !int.TryParse(userData.UserId, out var employeeId))
            return RedirectToAction(nameof(Login));

        if (!removeAvatar && (avatarFile is null || avatarFile.Length == 0))
        {
            TempData["ErrorMessage"] = "Vui lòng chọn một tệp ảnh đại diện để tải lên.";
            return RedirectToAction(nameof(Profile));
        }

        string? newAvatarPath = null;
        try
        {
            var existing = await employeeService.GetAsync(employeeId);
            var previousAvatarPath = existing.AvatarPath;

            string? targetAvatarPath;
            if (removeAvatar)
            {
                targetAvatarPath = null;
            }
            else
            {
                newAvatarPath = await fileStorageService.SaveAvatarAsync(avatarFile!);
                targetAvatarPath = newAvatarPath;
            }

            await employeeService.UpdateAvatarAsync(employeeId, targetAvatarPath);

            if (!string.Equals(previousAvatarPath, targetAvatarPath, StringComparison.OrdinalIgnoreCase))
                fileStorageService.TryDelete(previousAvatarPath);

            await RefreshAvatarClaimAsync(employeeId, existing.Email, $"{existing.LastName} {existing.FirstName}".Trim(), targetAvatarPath, userData.Roles ?? []);

            TempData["SuccessMessage"] = removeAvatar
                ? "Đã xóa ảnh đại diện."
                : "Cập nhật ảnh đại diện thành công.";
        }
        catch (Exception ex)
        {
            fileStorageService.TryDelete(newAvatarPath);
            TempData["ErrorMessage"] = ex.Message;
        }

        return RedirectToAction(nameof(Profile));
    }

    [HttpGet]
    public IActionResult AccessDenied()
    {
        Response.StatusCode = StatusCodes.Status403Forbidden;
        return View();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync();
        return RedirectToAction(nameof(Login));
    }

    private async Task RefreshAvatarClaimAsync(
        int employeeId,
        string email,
        string displayName,
        string? avatarPath,
        List<string> roles)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, employeeId.ToString()),
            new(nameof(WebUserData.UserId), employeeId.ToString()),
            new(nameof(WebUserData.UserName), email),
            new(nameof(WebUserData.DisplayName), displayName),
            new(nameof(WebUserData.Email), email),
            new(nameof(WebUserData.AvatarPath), avatarPath ?? string.Empty),
            new(ClaimTypes.Name, email),
            new(ClaimTypes.Email, email)
        };
        claims.AddRange(roles.Select(role => new Claim(ClaimTypes.Role, role)));

        var authResult = await HttpContext.AuthenticateAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(identity),
            authResult.Properties ?? new AuthenticationProperties());
    }

    private IActionResult RedirectToLocal(string? returnUrl)
        => Url.IsLocalUrl(returnUrl)
            ? LocalRedirect(returnUrl!)
            : RedirectToAction("Index", "Home");
}
