namespace SLib23T1080033.WebApp.Models;

public class ProfileViewModel
{
    public int EmployeeId { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public string? Address { get; set; }
    public DateTime? DateOfBirth { get; set; }
    public string? AvatarPath { get; set; }
    public List<string> Roles { get; set; } = [];
    public IFormFile? AvatarFile { get; set; }
}
