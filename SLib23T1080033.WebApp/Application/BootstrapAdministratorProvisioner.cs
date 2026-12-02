using System.Net.Mail;
using Dapper;
using SLib23T1080033.DataLayer.SQLServer;

namespace SLib23T1080033.WebApp.Application;

public class BootstrapAdministratorProvisioner(
    IConfiguration configuration,
    DbHelper dbHelper)
{
    public async Task ProvisionAsync()
    {
        var section = configuration.GetSection("BootstrapAdmin");
        var email = section["Email"];
        var password = section["Password"];
        var firstName = section["FirstName"];
        var lastName = section["LastName"];

        if (string.IsNullOrWhiteSpace(email)
            && string.IsNullOrWhiteSpace(password)
            && string.IsNullOrWhiteSpace(firstName)
            && string.IsNullOrWhiteSpace(lastName))
            return;

        if (string.IsNullOrWhiteSpace(email)
            || string.IsNullOrWhiteSpace(password)
            || string.IsNullOrWhiteSpace(firstName)
            || string.IsNullOrWhiteSpace(lastName))
            throw new InvalidOperationException(
                "BootstrapAdmin cần có Email, Password, FirstName và LastName.");

        email = email.Trim();
        firstName = firstName.Trim();
        lastName = lastName.Trim();

        if (!MailAddress.TryCreate(email, out var address)
            || !string.Equals(address.Address, email, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("BootstrapAdmin:Email không hợp lệ.");
        if (email.Length > 50 || firstName.Length > 50 || lastName.Length > 100)
            throw new InvalidOperationException("Thông tin BootstrapAdmin vượt quá độ dài cho phép.");
        if (password.Length > 50)
            throw new InvalidOperationException(
                "BootstrapAdmin:Password không được vượt quá 50 ký tự.");

        using var connection = dbHelper.GetConnection();
        await connection.OpenAsync();
        using var transaction = await connection.BeginTransactionAsync();

        const string findEmployeeSql = """
            SELECT EmployeeId, [Password], IsWorking
            FROM dbo.Employees
            WHERE Email = @Email
            """;

        var existing = await connection.QuerySingleOrDefaultAsync<BootstrapEmployee>(
            findEmployeeSql, new { Email = email }, transaction);

        int employeeId;
        if (existing is null)
        {
            const string insertEmployeeSql = """
                INSERT INTO dbo.Employees
                    (FirstName, LastName, Email, [Password], IsWorking)
                OUTPUT INSERTED.EmployeeId
                VALUES
                    (@FirstName, @LastName, @Email, @Password, 1)
                """;

            employeeId = await connection.QuerySingleAsync<int>(
                insertEmployeeSql,
                new { firstName, lastName, email, Password = password },
                transaction);
        }
        else
        {
            if (!existing.IsWorking)
                throw new InvalidOperationException(
                    "Tài khoản BootstrapAdmin đang bị vô hiệu hóa.");

            employeeId = existing.EmployeeId;
            if (string.IsNullOrWhiteSpace(existing.Password))
            {
                await connection.ExecuteAsync(
                    """
                    UPDATE dbo.Employees
                    SET [Password] = @Password
                    WHERE EmployeeId = @EmployeeId
                    """,
                    new { Password = password, EmployeeId = employeeId },
                    transaction);
            }
        }

        var adminRoleId = await connection.QuerySingleOrDefaultAsync<int?>(
            "SELECT RoleId FROM dbo.Roles WHERE RoleName = @RoleName AND IsActive = 1",
            new { RoleName = WebUserRoles.Administrator },
            transaction);

        if (adminRoleId is null)
            throw new InvalidOperationException(
                "Không tìm thấy role admin. Hãy chạy Database/AuthorizationSetup.sql trước.");

        await connection.ExecuteAsync(
            """
            IF NOT EXISTS (
                SELECT 1
                FROM dbo.EmployeeRoles
                WHERE EmployeeId = @EmployeeId AND RoleId = @RoleId
            )
                INSERT INTO dbo.EmployeeRoles (EmployeeId, RoleId)
                VALUES (@EmployeeId, @RoleId)
            """,
            new { EmployeeId = employeeId, RoleId = adminRoleId.Value },
            transaction);

        await transaction.CommitAsync();
    }

    private sealed class BootstrapEmployee
    {
        public int EmployeeId { get; set; }
        public string? Password { get; set; }
        public bool IsWorking { get; set; }
    }
}
