namespace SLib23T1080033.Models.Entities;

public class EmployeeLoginAccount
{
    public int EmployeeId { get; set; }
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? Password { get; set; }
    public bool IsWorking { get; set; }
    public string? AvatarPath { get; set; }
    public List<string> Roles { get; set; } = [];
}
