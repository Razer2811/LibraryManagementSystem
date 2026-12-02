/* Run after dbo.Employees has been created. */

IF OBJECT_ID(N'dbo.Roles', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Roles
    (
        RoleId      INT IDENTITY(1,1) NOT NULL,
        RoleName    NVARCHAR(50) NOT NULL,
        Description NVARCHAR(200) NULL,
        IsActive    BIT NOT NULL
            CONSTRAINT DF_Roles_IsActive DEFAULT (1),
        CONSTRAINT PK_Roles PRIMARY KEY (RoleId),
        CONSTRAINT UQ_Roles_RoleName UNIQUE (RoleName)
    );
END;
GO

IF OBJECT_ID(N'dbo.EmployeeRoles', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.EmployeeRoles
    (
        EmployeeId INT NOT NULL,
        RoleId     INT NOT NULL,
        AssignedAt DATETIME2(0) NOT NULL
            CONSTRAINT DF_EmployeeRoles_AssignedAt DEFAULT (SYSDATETIME()),
        CONSTRAINT PK_EmployeeRoles PRIMARY KEY (EmployeeId, RoleId),
        CONSTRAINT FK_EmployeeRoles_Employees
            FOREIGN KEY (EmployeeId) REFERENCES dbo.Employees(EmployeeId),
        CONSTRAINT FK_EmployeeRoles_Roles
            FOREIGN KEY (RoleId) REFERENCES dbo.Roles(RoleId)
    );

    CREATE INDEX IX_EmployeeRoles_RoleId
        ON dbo.EmployeeRoles(RoleId);
END;
GO

IF NOT EXISTS (SELECT 1 FROM dbo.Roles WHERE RoleName = N'Administrator')
    INSERT INTO dbo.Roles (RoleName, Description)
    VALUES (N'Administrator', N'Quản trị toàn hệ thống');

IF NOT EXISTS (SELECT 1 FROM dbo.Roles WHERE RoleName = N'Librarian')
    INSERT INTO dbo.Roles (RoleName, Description)
    VALUES (N'Librarian', N'Thủ thư, xử lý nghiệp vụ lưu thông');

IF NOT EXISTS (SELECT 1 FROM dbo.Roles WHERE RoleName = N'Employee')
    INSERT INTO dbo.Roles (RoleName, Description)
    VALUES (N'Employee', N'Nhân viên nghiệp vụ');
GO

INSERT INTO dbo.EmployeeRoles (EmployeeId, RoleId)
SELECT e.EmployeeId, r.RoleId
FROM dbo.Employees AS e
CROSS JOIN dbo.Roles AS r
WHERE e.IsWorking = 1
  AND r.RoleName = N'Employee'
  AND NOT EXISTS (
      SELECT 1
      FROM dbo.EmployeeRoles AS er
      WHERE er.EmployeeId = e.EmployeeId
  );
GO

IF NOT EXISTS (
    SELECT 1
    FROM sys.indexes
    WHERE name = N'UX_Employees_Email'
      AND object_id = OBJECT_ID(N'dbo.Employees')
)
BEGIN
    CREATE UNIQUE INDEX UX_Employees_Email
        ON dbo.Employees(Email);
END;
GO
