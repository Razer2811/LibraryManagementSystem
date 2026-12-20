using System.ComponentModel.DataAnnotations;
using SLib23T1080033.Models.DTOs;

namespace SLib23T1080033.WebApp.Models;

public class EditEmployeeViewModel : EmployeeDTO
{
    [StringLength(50)]
    [DataType(DataType.Password)]
    public string? NewPassword { get; set; }

    public IFormFile? AvatarFile { get; set; }

    public bool RemoveAvatar { get; set; }
}
