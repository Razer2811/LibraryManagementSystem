using SLib23T1080033.Models.Entities;

namespace SLib23T1080033.DataLayer.Interfaces;

public interface IAccountRepository
{
    Task<EmployeeLoginAccount?> GetLoginAccountAsync(string email);
}
