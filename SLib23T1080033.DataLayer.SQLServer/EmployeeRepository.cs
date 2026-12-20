using Dapper;
using SLib23T1080033.DataLayer.Interfaces;
using SLib23T1080033.Models.DTOs;

namespace SLib23T1080033.DataLayer.SQLServer;

public class EmployeeRepository : IEmployeeRepository
{
    private readonly DbHelper _dbHelper;

    public EmployeeRepository(DbHelper dbHelper)
    {
        _dbHelper = dbHelper;
    }

    public async Task<EmployeePageDTO> GetPageAsync(
        string? name,
        bool? isWorking,
        int page,
        int pageSize)
    {
        using var connection = _dbHelper.GetConnection();

        const string sql = """
            SELECT COUNT(*)
            FROM dbo.Employees e
            WHERE (@IsWorking IS NULL OR e.IsWorking = @IsWorking)
              AND (
                    @Name IS NULL
                    OR CONCAT(e.LastName, N' ', e.FirstName) LIKE N'%' + @Name + N'%'
                    OR e.Email LIKE N'%' + @Name + N'%'
                  );

            SELECT e.EmployeeId, e.FirstName, e.LastName, e.DateOfBirth,
                   e.Email, e.Phone, e.Address, e.IsWorking, e.AvatarPath
            FROM dbo.Employees e
            WHERE (@IsWorking IS NULL OR e.IsWorking = @IsWorking)
              AND (
                    @Name IS NULL
                    OR CONCAT(e.LastName, N' ', e.FirstName) LIKE N'%' + @Name + N'%'
                    OR e.Email LIKE N'%' + @Name + N'%'
                  )
            ORDER BY e.EmployeeId DESC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """;

        using var results = await connection.QueryMultipleAsync(sql, new
        {
            Name = name,
            IsWorking = isWorking,
            Offset = (long)(page - 1) * pageSize,
            PageSize = pageSize
        });

        var totalCount = await results.ReadSingleAsync<int>();
        var employees = (await results.ReadAsync<EmployeeDTO>()).AsList();

        return new EmployeePageDTO
        {
            Items = employees,
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount
        };
    }

    public async Task<EmployeeDTO?> GetAsync(int id)
    {
        using var connection = _dbHelper.GetConnection();

        const string sql = """
            SELECT EmployeeId, FirstName, LastName, DateOfBirth,
                   Email, Phone, Address, IsWorking, AvatarPath
            FROM dbo.Employees
            WHERE EmployeeId = @Id
            """;

        return await connection.QueryFirstOrDefaultAsync<EmployeeDTO>(
            sql, new { Id = id });
    }

    public async Task<int> AddAsync(
        EmployeeDTO employee,
        string password,
        string roleName)
    {
        using var connection = _dbHelper.GetConnection();
        await connection.OpenAsync();
        using var transaction = await connection.BeginTransactionAsync();

        const string insertEmployeeSql = """
            INSERT INTO dbo.Employees
                (FirstName, LastName, DateOfBirth, Email, Phone, Address,
                 [Password], IsWorking, AvatarPath)
            OUTPUT INSERTED.EmployeeId
            VALUES
                (@FirstName, @LastName, @DateOfBirth, @Email, @Phone, @Address,
                 @Password, @IsWorking, @AvatarPath)
            """;

        var employeeId = await connection.QuerySingleAsync<int>(
            insertEmployeeSql,
            new
            {
                employee.FirstName,
                employee.LastName,
                employee.DateOfBirth,
                employee.Email,
                employee.Phone,
                employee.Address,
                Password = password,
                employee.IsWorking,
                employee.AvatarPath
            },
            transaction);

        const string insertRoleSql = """
            INSERT INTO dbo.EmployeeRoles (EmployeeId, RoleId)
            SELECT @EmployeeId, RoleId
            FROM dbo.Roles
            WHERE RoleName = @RoleName AND IsActive = 1
            """;

        var assignedRoles = await connection.ExecuteAsync(
            insertRoleSql,
            new { EmployeeId = employeeId, RoleName = roleName },
            transaction);

        if (assignedRoles != 1)
            throw new InvalidOperationException("Không tìm thấy role hợp lệ để gán cho nhân viên.");

        await transaction.CommitAsync();
        return 1;
    }

    public async Task<int> UpdateAsync(EmployeeDTO employee, string? newPassword)
    {
        using var connection = _dbHelper.GetConnection();

        const string sql = """
            UPDATE dbo.Employees
            SET FirstName = @FirstName,
                LastName = @LastName,
                DateOfBirth = @DateOfBirth,
                Email = @Email,
                Phone = @Phone,
                Address = @Address,
                AvatarPath = @AvatarPath,
                [Password] = COALESCE(@NewPassword, [Password])
            WHERE EmployeeId = @EmployeeId
            """;

        return await connection.ExecuteAsync(sql, new
        {
            employee.FirstName,
            employee.LastName,
            employee.DateOfBirth,
            employee.Email,
            employee.Phone,
            employee.Address,
            employee.AvatarPath,
            employee.EmployeeId,
            NewPassword = newPassword
        });
    }

    public async Task<int> UpdateAvatarPathAsync(int id, string? avatarPath)
    {
        using var connection = _dbHelper.GetConnection();

        const string sql = """
            UPDATE dbo.Employees
            SET AvatarPath = @AvatarPath
            WHERE EmployeeId = @Id
            """;

        return await connection.ExecuteAsync(sql, new
        {
            Id = id,
            AvatarPath = avatarPath
        });
    }

    public async Task<int> UpdateWorkingStatusAsync(
        int id,
        bool currentValue,
        bool newValue)
    {
        using var connection = _dbHelper.GetConnection();

        const string sql = """
            UPDATE dbo.Employees
            SET IsWorking = @NewValue
            WHERE EmployeeId = @Id
              AND IsWorking = @CurrentValue
            """;

        return await connection.ExecuteAsync(sql, new
        {
            Id = id,
            CurrentValue = currentValue,
            NewValue = newValue
        });
    }

    public async Task<int> DeleteAsync(int id)
    {
        using var connection = _dbHelper.GetConnection();
        await connection.OpenAsync();
        using var transaction = await connection.BeginTransactionAsync();

        const string deleteRolesSql = """
            DELETE FROM dbo.EmployeeRoles
            WHERE EmployeeId = @Id
            """;

        await connection.ExecuteAsync(deleteRolesSql, new { Id = id }, transaction);

        const string deleteEmployeeSql = """
            DELETE FROM dbo.Employees
            WHERE EmployeeId = @Id
            """;

        var affected = await connection.ExecuteAsync(
            deleteEmployeeSql, new { Id = id }, transaction);
        await transaction.CommitAsync();
        return affected;
    }

    public async Task<bool> IsInUseAsync(int id)
    {
        using var connection = _dbHelper.GetConnection();

        const string sql = """
            SELECT CAST(CASE WHEN EXISTS (
                SELECT 1
                FROM dbo.Loans
                WHERE EmployeeId = @Id
            ) THEN 1 ELSE 0 END AS BIT)
            """;

        return await connection.ExecuteScalarAsync<bool>(sql, new { Id = id });
    }
}
