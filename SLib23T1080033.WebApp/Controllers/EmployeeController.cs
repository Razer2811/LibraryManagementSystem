using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SLib23T1080033.BusinessLayer;
using SLib23T1080033.Models.Entities;
using SLib23T1080033.Models.DTOs;
using SLib23T1080033.WebApp.Application;
using SLib23T1080033.WebApp.Models;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace SLib23T1080033.WebApp.Controllers;

[Authorize(Roles = $"{WebUserRoles.Administrator}")]
public class EmployeeController(
    EmployeeService employeeService,
    IFileStorageService fileStorageService) : Controller
{
    [Authorize]
    [HttpGet]
    public async Task<IActionResult> Index(
        string? name,
        bool? isWorking,
        int page = 1,
        int pageSize = 10)
    {
        try
        {
            var employees = await employeeService.GetPageAsync(
                name, isWorking, page, pageSize);

            ViewBag.Name = name?.Trim();
            ViewBag.IsWorking = isWorking;
            return View(employees);
        }
        catch (Exception ex)
        {
            TempData["ErrorMessage"] = ex.Message;
            ViewBag.Name = name?.Trim();
            ViewBag.IsWorking = isWorking;
            return View(new EmployeePageDTO
            {
                Page = Math.Max(page, 1),
                PageSize = pageSize <= 0 ? 10 : Math.Min(pageSize, 100)
            });
        }
    }

    [HttpGet]
    public IActionResult CreateEmployee()
    {
        var model = new CreateEmployeeViewModel();
        LoadRoles(model.RoleName);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateEmployee(CreateEmployeeViewModel model)
    {
        if (!ModelState.IsValid)
        {
            LoadRoles(model.RoleName);
            return View(model);
        }

        if (model.RoleName is not (
            WebUserRoles.Administrator or WebUserRoles.Librarian or WebUserRoles.Employee))
        {
            ModelState.AddModelError(nameof(model.RoleName), "Role không hợp lệ.");
            LoadRoles(model.RoleName);
            return View(model);
        }

        string? uploadedAvatarPath = null;
        try
        {
            if (model.AvatarFile is { Length: > 0 })
                uploadedAvatarPath = await fileStorageService.SaveAvatarAsync(model.AvatarFile);

            var employee = new EmployeeDTO
            {
                FirstName = model.FirstName,
                LastName = model.LastName,
                DateOfBirth = model.DateOfBirth,
                Email = model.Email,
                Phone = model.Phone,
                Address = model.Address,
                AvatarPath = uploadedAvatarPath
            };
            await employeeService.AddAsync(employee, model.InitialPassword, model.RoleName);
            TempData["SuccessMessage"] = "Thêm nhân viên thành công.";
            return RedirectToAction(nameof(Index));
        }
        catch (Exception ex)
        {
            fileStorageService.TryDelete(uploadedAvatarPath);
            ModelState.AddModelError(string.Empty, ex.Message);
            LoadRoles(model.RoleName);
            return View(model);
        }
    }

    [HttpGet]
    public async Task<IActionResult> EditEmployee(int id)
    {
        try
        {
            var employee = await employeeService.GetAsync(id);
            return View(new EditEmployeeViewModel
            {
                EmployeeId = employee.EmployeeId,
                FirstName = employee.FirstName,
                LastName = employee.LastName,
                DateOfBirth = employee.DateOfBirth,
                Email = employee.Email,
                Phone = employee.Phone,
                Address = employee.Address,
                IsWorking = employee.IsWorking,
                AvatarPath = employee.AvatarPath
            });
        }
        catch (Exception ex)
        {
            TempData["ErrorMessage"] = ex.Message;
            return RedirectToAction(nameof(Index));
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EditEmployee(int id, EditEmployeeViewModel employee)
    {
        if (id != employee.EmployeeId)
            return BadRequest();

        if (!ModelState.IsValid)
            return View(employee);

        EmployeeDTO existingEmployee;
        try
        {
            existingEmployee = await employeeService.GetAsync(id);
            employee.IsWorking = existingEmployee.IsWorking;
            employee.AvatarPath = existingEmployee.AvatarPath;
        }
        catch (Exception ex)
        {
            TempData["ErrorMessage"] = ex.Message;
            return RedirectToAction(nameof(Index));
        }

        var previousAvatarPath = existingEmployee.AvatarPath;
        string? newAvatarPath = null;
        try
        {
            if (employee.AvatarFile is { Length: > 0 })
            {
                newAvatarPath = await fileStorageService.SaveAvatarAsync(employee.AvatarFile);
                employee.AvatarPath = newAvatarPath;
            }
            else if (employee.RemoveAvatar)
            {
                employee.AvatarPath = null;
            }

            var newPassword = string.IsNullOrWhiteSpace(employee.NewPassword)
                ? null
                : employee.NewPassword;

            await employeeService.UpdateAsync(id, employee, newPassword);

            if ((newAvatarPath is not null || employee.RemoveAvatar)
                && !string.Equals(previousAvatarPath, employee.AvatarPath, StringComparison.OrdinalIgnoreCase))
            {
                fileStorageService.TryDelete(previousAvatarPath);
            }

            await RefreshCurrentUserClaimsIfSelfAsync(id, employee);

            TempData["SuccessMessage"] = "Cập nhật nhân viên thành công.";
            return RedirectToAction(nameof(Index));
        }
        catch (Exception ex)
        {
            fileStorageService.TryDelete(newAvatarPath);
            employee.AvatarPath = previousAvatarPath;
            ModelState.AddModelError(string.Empty, ex.Message);
            return View(employee);
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetWorking(int id, bool working)
    {
        try
        {
            await employeeService.SetWorkingAsync(id, working);
            TempData["SuccessMessage"] = working
                ? "Đã khôi phục trạng thái làm việc cho nhân viên."
                : "Đã chuyển nhân viên sang trạng thái ngừng làm việc.";
        }
        catch (Exception ex)
        {
            TempData["ErrorMessage"] = ex.Message;
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> DeleteEmployee(int id)
    {
        try
        {
            return View(await employeeService.GetAsync(id));
        }
        catch (Exception ex)
        {
            TempData["ErrorMessage"] = ex.Message;
            return RedirectToAction(nameof(Index));
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteEmployeeConfirmed(int id)
    {
        try
        {
            var existing = await employeeService.GetAsync(id);
            await employeeService.DeleteAsync(id);
            fileStorageService.TryDelete(existing.AvatarPath);
            TempData["SuccessMessage"] = "Xóa nhân viên thành công.";
        }
        catch (Exception ex)
        {
            TempData["ErrorMessage"] = ex.Message;
        }

        return RedirectToAction(nameof(Index));
    }

    private async Task RefreshCurrentUserClaimsIfSelfAsync(int editedEmployeeId, EmployeeDTO updatedEmployee)
    {
        var currentUser = User.GetUserData();
        if (currentUser is null
            || !int.TryParse(currentUser.UserId, out var currentEmployeeId)
            || currentEmployeeId != editedEmployeeId)
        {
            return;
        }

        var email = updatedEmployee.Email.Trim();
        var displayName = $"{updatedEmployee.LastName.Trim()} {updatedEmployee.FirstName.Trim()}";
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, editedEmployeeId.ToString()),
            new(nameof(WebUserData.UserId), editedEmployeeId.ToString()),
            new(nameof(WebUserData.UserName), email),
            new(nameof(WebUserData.DisplayName), displayName),
            new(nameof(WebUserData.Email), email),
            new(nameof(WebUserData.AvatarPath), updatedEmployee.AvatarPath ?? string.Empty),
            new(ClaimTypes.Name, email),
            new(ClaimTypes.Email, email)
        };
        if (currentUser.Roles is not null)
            claims.AddRange(currentUser.Roles.Select(role => new Claim(ClaimTypes.Role, role)));

        var authResult = await HttpContext.AuthenticateAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(identity),
            authResult.Properties ?? new AuthenticationProperties());
    }

    private void LoadRoles(string? selectedRole)
    {
        ViewBag.Roles = new SelectList(
            new[]
            {
                new { RoleName = WebUserRoles.Employee, DisplayName = "Nhân viên" },
                new { RoleName = WebUserRoles.Librarian, DisplayName = "Thủ thư" },
                new { RoleName = WebUserRoles.Administrator, DisplayName = "Quản trị viên" }
            },
            "RoleName",
            "DisplayName",
            selectedRole);
    }
}
