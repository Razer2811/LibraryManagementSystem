using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SLib23T1080033.BusinessLayer;
using SLib23T1080033.Models.Entities;
using SLib23T1080033.Models.DTOs;
using SLib23T1080033.WebApp.Models;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace SLib23T1080033.WebApp.Controllers;

[Authorize(Roles = $"{WebUserRoles.Administrator}")]
public class EmployeeController(
    EmployeeService employeeService) : Controller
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

        try
        {
            var employee = new EmployeeDTO
            {
                FirstName = model.FirstName,
                LastName = model.LastName,
                DateOfBirth = model.DateOfBirth,
                Email = model.Email,
                Phone = model.Phone,
                Address = model.Address
            };
            await employeeService.AddAsync(employee, model.InitialPassword, model.RoleName);
            TempData["SuccessMessage"] = "Thêm nhân viên thành công.";
            return RedirectToAction(nameof(Index));
        }
        catch (Exception ex)
        {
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
                IsWorking = employee.IsWorking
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

        try
        {
            var newPassword = string.IsNullOrWhiteSpace(employee.NewPassword)
                ? null
                : employee.NewPassword;

            await employeeService.UpdateAsync(id, employee, newPassword);
            TempData["SuccessMessage"] = "Cập nhật nhân viên thành công.";
            return RedirectToAction(nameof(Index));
        }
        catch (Exception ex)
        {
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
            await employeeService.DeleteAsync(id);
            TempData["SuccessMessage"] = "Xóa nhân viên thành công.";
        }
        catch (Exception ex)
        {
            TempData["ErrorMessage"] = ex.Message;
        }

        return RedirectToAction(nameof(Index));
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
