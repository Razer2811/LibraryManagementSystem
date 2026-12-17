/*
 * Script tạo bảng quản lý Phiếu tạm (yêu cầu lấy sách) trước khi quét mã vạch chốt Phiếu mượn chính thức.
 * Chạy sau khi các bảng Members, Employees, Books, BookCopies, Loans đã tồn tại trong LibraryManagementDB.
 * Ứng dụng WebApp cũng tự động chạy kiểm tra tạo bảng này khi khởi động.
 */

IF OBJECT_ID(N'dbo.LoanRequests', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.LoanRequests
    (
        LoanRequestId         INT IDENTITY(1,1) NOT NULL,
        RequestCode           VARCHAR(30)       NOT NULL,
        MemberId              INT               NOT NULL,
        EmployeeId            INT               NULL,
        CreatedAt             DATETIME2(0)      NOT NULL
            CONSTRAINT DF_LoanRequests_CreatedAt DEFAULT (SYSDATETIME()),
        ExpiresAt             DATETIME2(0)      NULL,
        RequestStatus         VARCHAR(20)       NOT NULL
            CONSTRAINT DF_LoanRequests_RequestStatus DEFAULT ('Pending'),
        ConvertedLoanId       INT               NULL,
        ConvertedAt           DATETIME2(0)      NULL,
        ConvertedByEmployeeId INT               NULL,
        Notes                 NVARCHAR(500)     NULL,
        CONSTRAINT PK_LoanRequests PRIMARY KEY (LoanRequestId),
        CONSTRAINT UQ_LoanRequests_RequestCode UNIQUE (RequestCode),
        CONSTRAINT CK_LoanRequests_RequestStatus
            CHECK (RequestStatus IN ('Pending', 'Converted', 'Cancelled')),
        CONSTRAINT FK_LoanRequests_Members
            FOREIGN KEY (MemberId) REFERENCES dbo.Members(MemberId),
        CONSTRAINT FK_LoanRequests_Employees
            FOREIGN KEY (EmployeeId) REFERENCES dbo.Employees(EmployeeId),
        CONSTRAINT FK_LoanRequests_Loans
            FOREIGN KEY (ConvertedLoanId) REFERENCES dbo.Loans(LoanId),
        CONSTRAINT FK_LoanRequests_ConvertedByEmployees
            FOREIGN KEY (ConvertedByEmployeeId) REFERENCES dbo.Employees(EmployeeId)
    );

    CREATE INDEX IX_LoanRequests_Status_CreatedAt
        ON dbo.LoanRequests(RequestStatus, CreatedAt DESC);

    CREATE INDEX IX_LoanRequests_MemberId
        ON dbo.LoanRequests(MemberId);
END;
GO

IF OBJECT_ID(N'dbo.LoanRequestItems', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.LoanRequestItems
    (
        LoanRequestItemId INT IDENTITY(1,1) NOT NULL,
        LoanRequestId     INT               NOT NULL,
        BookId            INT               NOT NULL,
        LocationSummary   NVARCHAR(300)     NULL,
        MatchedBookCopyId INT               NULL,
        ItemStatus        VARCHAR(20)       NOT NULL
            CONSTRAINT DF_LoanRequestItems_ItemStatus DEFAULT ('Pending'),
        Notes             NVARCHAR(500)     NULL,
        CONSTRAINT PK_LoanRequestItems PRIMARY KEY (LoanRequestItemId),
        CONSTRAINT UQ_LoanRequestItems_Request_Book UNIQUE (LoanRequestId, BookId),
        CONSTRAINT CK_LoanRequestItems_ItemStatus
            CHECK (ItemStatus IN ('Pending', 'Fulfilled', 'Skipped')),
        CONSTRAINT FK_LoanRequestItems_LoanRequests
            FOREIGN KEY (LoanRequestId) REFERENCES dbo.LoanRequests(LoanRequestId) ON DELETE CASCADE,
        CONSTRAINT FK_LoanRequestItems_Books
            FOREIGN KEY (BookId) REFERENCES dbo.Books(BookId),
        CONSTRAINT FK_LoanRequestItems_BookCopies
            FOREIGN KEY (MatchedBookCopyId) REFERENCES dbo.BookCopies(BookCopyId)
    );

    CREATE INDEX IX_LoanRequestItems_LoanRequestId
        ON dbo.LoanRequestItems(LoanRequestId);
END;
GO
