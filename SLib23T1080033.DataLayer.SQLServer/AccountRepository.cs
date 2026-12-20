using Dapper;
using SLib23T1080033.DataLayer.Interfaces;
using SLib23T1080033.Models.Entities;

namespace SLib23T1080033.DataLayer.SQLServer;

public class AccountRepository(DbHelper dbHelper) : IAccountRepository
{
    public async Task<EmployeeLoginAccount?> GetLoginAccountAsync(string email)
    {
        using var connection = dbHelper.GetConnection();

        const string accountSql = """
            SELECT EmployeeId, FirstName, LastName, Email, [Password], IsWorking, AvatarPath
            FROM dbo.Employees
            WHERE Email = @Email
            """;

        var account = await connection.QuerySingleOrDefaultAsync<EmployeeLoginAccount>(
            accountSql, new { Email = email });

        if (account is null)
            return null;

        const string rolesSql = """
            SELECT r.RoleName
            FROM dbo.EmployeeRoles er
            INNER JOIN dbo.Roles r ON r.RoleId = er.RoleId
            WHERE er.EmployeeId = @EmployeeId
              AND r.IsActive = 1
            """;

        account.Roles = (await connection.QueryAsync<string>(
            rolesSql, new { account.EmployeeId })).AsList();

        return account;
    }

}
