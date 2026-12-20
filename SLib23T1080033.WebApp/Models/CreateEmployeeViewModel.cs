using System.ComponentModel.DataAnnotations;
using SLib23T1080033.WebApp;

namespace SLib23T1080033.WebApp.Models;

public class CreateEmployeeViewModel
{
    [Required]
    [StringLength(50)]
    public string FirstName { get; set; } = string.Empty;

    [Required]
    [StringLength(100)]
    public string LastName { get; set; } = string.Empty;

    [DataType(DataType.Date)]
    public DateTime? DateOfBirth { get; set; }

    [Required]
    [EmailAddress]
    [StringLength(50)]
    public string Email { get; set; } = string.Empty;

    [StringLength(50)]
    public string? Phone { get; set; }

    [StringLength(255)]
    public string? Address { get; set; }

    [Required]
    [StringLength(50)]
    [DataType(DataType.Password)]
    public string InitialPassword { get; set; } = string.Empty;

    [Required]
    public string RoleName { get; set; } = WebUserRoles.Employee;

    public IFormFile? AvatarFile { get; set; }
}
