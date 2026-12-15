using Dapper;
using SLib23T1080033.DataLayer.Interfaces;
using SLib23T1080033.Models.Constant;
using SLib23T1080033.Models.DTOs;

namespace SLib23T1080033.DataLayer.SQLServer;

public class LoanRepository : ILoanRepository
{
    private readonly DbHelper _dbHelper;

    public LoanRepository(DbHelper dbHelper)
    {
        _dbHelper = dbHelper;
    }

    private const string LoanSummarySelectSql = """
        SELECT
            l.LoanId,
            l.LoanCode,
            l.MemberId,
            l.EmployeeId,
            l.BorrowedAt,
            l.LoanStatus,
            l.Notes,
            m.MemberCode,
            m.FullName AS MemberFullName,
            mt.TypeName AS MemberTypeName,
            m.Phone AS MemberPhone,
            m.Email AS MemberEmail,
            m.MemberStatus,
            CASE
                WHEN e.EmployeeId IS NULL THEN NULL
                ELSE LTRIM(RTRIM(CONCAT(e.LastName, N' ', e.FirstName)))
            END AS EmployeeName,
            ISNULL(agg.TotalItems, 0) AS TotalItems,
            ISNULL(agg.BorrowedItemsCount, 0) AS BorrowedItemsCount,
            ISNULL(agg.ReturnedItemsCount, 0) AS ReturnedItemsCount,
            ISNULL(agg.LostItemsCount, 0) AS LostItemsCount,
            ISNULL(agg.OverdueItemsCount, 0) AS OverdueItemsCount,
            agg.NearestDueAt
        FROM dbo.Loans l
        INNER JOIN dbo.Members m ON m.MemberId = l.MemberId
        INNER JOIN dbo.MemberTypes mt ON mt.MemberTypeId = m.MemberTypeId
        LEFT JOIN dbo.Employees e ON e.EmployeeId = l.EmployeeId
        OUTER APPLY (
            SELECT
                COUNT(*) AS TotalItems,
                SUM(CASE WHEN li.ItemStatus = 'Borrowed' THEN 1 ELSE 0 END) AS BorrowedItemsCount,
                SUM(CASE WHEN li.ItemStatus = 'Returned' THEN 1 ELSE 0 END) AS ReturnedItemsCount,
                SUM(CASE WHEN li.ItemStatus = 'Lost' THEN 1 ELSE 0 END) AS LostItemsCount,
                SUM(CASE WHEN li.ItemStatus = 'Borrowed' AND li.DueAt < SYSDATETIME() THEN 1 ELSE 0 END) AS OverdueItemsCount,
                MIN(CASE WHEN li.ItemStatus = 'Borrowed' THEN li.DueAt ELSE NULL END) AS NearestDueAt
            FROM dbo.LoanItems li
            WHERE li.LoanId = l.LoanId
        ) agg
        """;

    private const string LoanFilterWhereSql = """
        WHERE (@Status IS NULL OR l.LoanStatus = @Status)
          AND (@OnlyOverdue = 0 OR EXISTS (
                SELECT 1
                FROM dbo.LoanItems liOver
                WHERE liOver.LoanId = l.LoanId
                  AND liOver.ItemStatus = 'Borrowed'
                  AND liOver.DueAt < SYSDATETIME()
          ))
          AND (@Keyword IS NULL OR (
                l.LoanCode LIKE N'%' + @Keyword + N'%'
             OR m.MemberCode LIKE N'%' + @Keyword + N'%'
             OR m.FullName LIKE N'%' + @Keyword + N'%'
             OR m.Phone LIKE N'%' + @Keyword + N'%'
             OR EXISTS (
                    SELECT 1
                    FROM dbo.LoanItems liSearch
                    INNER JOIN dbo.BookCopies bcSearch ON bcSearch.BookCopyId = liSearch.BookCopyId
                    INNER JOIN dbo.Books bSearch ON bSearch.BookId = bcSearch.BookId
                    WHERE liSearch.LoanId = l.LoanId
                      AND (
                            bcSearch.Barcode LIKE N'%' + @Keyword + N'%'
                         OR bSearch.Title LIKE N'%' + @Keyword + N'%'
                      )
             )
          ))
        """;

    private const string LoanItemSelectSql = """
        SELECT
            li.LoanItemId,
            li.LoanId,
            li.BookCopyId,
            li.DueAt,
            li.ReturnedAt,
            li.ItemStatus,
            li.ReturnCondition,
            li.Notes,
            l.LoanCode,
            l.LoanStatus,
            l.BorrowedAt,
            m.MemberId,
            m.MemberCode,
            m.FullName AS MemberFullName,
            m.Phone AS MemberPhone,
            m.MemberStatus,
            m.ExpiredAt AS MemberExpiredAt,
            mt.LoanPeriodDays AS MemberLoanPeriodDays,
            mt.MaxRenewals AS MemberMaxRenewals,
            b.BookId,
            b.Title AS BookTitle,
            b.ISBN,
            bc.Barcode,
            bc.CopyCondition,
            bc.CopyStatus,
            bc.LocationId,
            loc.LocationName,
            loc.Floor,
            loc.Room,
            loc.Shelf
        FROM dbo.LoanItems li
        INNER JOIN dbo.Loans l ON l.LoanId = li.LoanId
        INNER JOIN dbo.Members m ON m.MemberId = l.MemberId
        INNER JOIN dbo.MemberTypes mt ON mt.MemberTypeId = m.MemberTypeId
        INNER JOIN dbo.BookCopies bc ON bc.BookCopyId = li.BookCopyId
        INNER JOIN dbo.Books b ON b.BookId = bc.BookId
        LEFT JOIN dbo.Locations loc ON loc.LocationId = bc.LocationId
        """;

    public async Task<LoanPageDTO> GetPageAsync(
        string? status,
        string? keyword,
        bool onlyOverdue,
        int page,
        int pageSize)
    {
        using var connection = _dbHelper.GetConnection();

        var sql = $"""
            SELECT
                COUNT(*) AS AllLoansCount,
                ISNULL(SUM(CASE WHEN LoanStatus = 'Active' THEN 1 ELSE 0 END), 0) AS ActiveLoansCount,
                ISNULL(SUM(CASE WHEN LoanStatus = 'Completed' THEN 1 ELSE 0 END), 0) AS CompletedLoansCount
            FROM dbo.Loans;

            SELECT COUNT(*)
            FROM dbo.LoanItems
            WHERE ItemStatus = 'Borrowed' AND DueAt < SYSDATETIME();

            SELECT COUNT(*)
            FROM dbo.Loans l
            INNER JOIN dbo.Members m ON m.MemberId = l.MemberId
            {LoanFilterWhereSql};

            {LoanSummarySelectSql}
            {LoanFilterWhereSql}
            ORDER BY
                CASE WHEN l.LoanStatus = 'Active' THEN 0 ELSE 1 END,
                l.BorrowedAt DESC,
                l.LoanId DESC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """;

        using var multi = await connection.QueryMultipleAsync(sql, new
        {
            Status = status,
            Keyword = keyword,
            OnlyOverdue = onlyOverdue ? 1 : 0,
            Offset = (long)(page - 1) * pageSize,
            PageSize = pageSize
        });

        var stats = await multi.ReadSingleAsync<(int AllLoansCount, int ActiveLoansCount, int CompletedLoansCount)>();
        var overdueItemsCount = await multi.ReadSingleAsync<int>();
        var totalCount = await multi.ReadSingleAsync<int>();
        var items = (await multi.ReadAsync<LoanDTO>()).AsList();

        return new LoanPageDTO
        {
            Items = items,
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount,
            AllLoansCount = stats.AllLoansCount,
            ActiveLoansCount = stats.ActiveLoansCount,
            CompletedLoansCount = stats.CompletedLoansCount,
            OverdueItemsCount = overdueItemsCount
        };
    }

    public async Task<IReadOnlyList<LoanDTO>> ListForPrintAsync(
        string? status,
        string? keyword,
        bool onlyOverdue)
    {
        using var connection = _dbHelper.GetConnection();

        var sql = $"""
            {LoanSummarySelectSql}
            {LoanFilterWhereSql}
            ORDER BY
                CASE WHEN l.LoanStatus = 'Active' THEN 0 ELSE 1 END,
                l.BorrowedAt DESC,
                l.LoanId DESC;
            """;

        return (await connection.QueryAsync<LoanDTO>(sql, new
        {
            Status = status,
            Keyword = keyword,
            OnlyOverdue = onlyOverdue ? 1 : 0
        })).AsList();
    }

    public async Task<LoanDetailDTO?> GetDetailAsync(int loanId)
    {
        using var connection = _dbHelper.GetConnection();

        var sql = $"""
            {LoanSummarySelectSql}
            WHERE l.LoanId = @LoanId;

            {LoanItemSelectSql}
            WHERE li.LoanId = @LoanId
            ORDER BY
                CASE WHEN li.ItemStatus = 'Borrowed' THEN 0 ELSE 1 END,
                li.DueAt ASC,
                li.LoanItemId ASC;
            """;

        using var multi = await connection.QueryMultipleAsync(sql, new { LoanId = loanId });
        var loan = await multi.ReadFirstOrDefaultAsync<LoanDTO>();
        if (loan is null)
            return null;

        var items = (await multi.ReadAsync<LoanItemDTO>()).AsList();
        return new LoanDetailDTO
        {
            Loan = loan,
            Items = items
        };
    }

    public async Task<IReadOnlyList<MemberBorrowLookupDTO>> SearchMembersForBorrowAsync(
        string? keyword,
        int limit = 15)
    {
        using var connection = _dbHelper.GetConnection();

        const string sql = """
            SELECT TOP (@Limit)
                m.MemberId,
                m.MemberCode,
                m.FullName,
                m.Phone,
                m.Email,
                m.Organization,
                m.MemberStatus,
                m.ExpiredAt,
                m.MemberTypeId,
                mt.TypeName AS MemberTypeName,
                mt.MaxActiveLoans,
                mt.LoanPeriodDays,
                mt.MaxRenewals,
                ISNULL(activeStats.CurrentBorrowedCount, 0) AS CurrentBorrowedCount,
                ISNULL(activeStats.OverdueCount, 0) AS OverdueCount
            FROM dbo.Members m
            INNER JOIN dbo.MemberTypes mt ON mt.MemberTypeId = m.MemberTypeId
            OUTER APPLY (
                SELECT
                    COUNT(*) AS CurrentBorrowedCount,
                    SUM(CASE WHEN li.DueAt < SYSDATETIME() THEN 1 ELSE 0 END) AS OverdueCount
                FROM dbo.Loans l
                INNER JOIN dbo.LoanItems li ON li.LoanId = l.LoanId
                WHERE l.MemberId = m.MemberId
                  AND l.LoanStatus = 'Active'
                  AND li.ItemStatus = 'Borrowed'
            ) activeStats
            WHERE (@Keyword IS NULL OR (
                    m.MemberCode LIKE N'%' + @Keyword + N'%'
                 OR m.FullName LIKE N'%' + @Keyword + N'%'
                 OR m.Phone LIKE N'%' + @Keyword + N'%'
                 OR m.Email LIKE N'%' + @Keyword + N'%'
            ))
            ORDER BY
                CASE WHEN m.MemberCode = @Keyword THEN 0 ELSE 1 END,
                CASE WHEN m.MemberStatus = 'Active' THEN 0 ELSE 1 END,
                m.FullName ASC;
            """;

        var members = (await connection.QueryAsync<MemberBorrowLookupDTO>(sql, new
        {
            Keyword = keyword,
            Limit = limit
        })).AsList();

        if (members.Count > 0)
        {
            var memberIds = members.Select(m => m.MemberId).ToList();
            const string activeBooksSql = """
                SELECT DISTINCT l.MemberId, bc.BookId
                FROM dbo.Loans l
                INNER JOIN dbo.LoanItems li ON li.LoanId = l.LoanId
                INNER JOIN dbo.BookCopies bc ON bc.BookCopyId = li.BookCopyId
                WHERE l.MemberId IN @MemberIds
                  AND l.LoanStatus = 'Active'
                  AND li.ItemStatus = 'Borrowed';
                """;

            var pairs = await connection.QueryAsync<(int MemberId, int BookId)>(activeBooksSql, new { MemberIds = memberIds });
            var lookup = pairs.GroupBy(p => p.MemberId)
                              .ToDictionary(g => g.Key, g => (IReadOnlyList<int>)g.Select(x => x.BookId).ToList());

            foreach (var m in members)
            {
                if (lookup.TryGetValue(m.MemberId, out var bookIds))
                    m.ActiveBorrowedBookIds = bookIds;
            }
        }

        return members;
    }

    public async Task<MemberBorrowLookupDTO?> GetMemberForBorrowAsync(int memberId)
    {
        using var connection = _dbHelper.GetConnection();

        const string sql = """
            SELECT
                m.MemberId,
                m.MemberCode,
                m.FullName,
                m.Phone,
                m.Email,
                m.Organization,
                m.MemberStatus,
                m.ExpiredAt,
                m.MemberTypeId,
                mt.TypeName AS MemberTypeName,
                mt.MaxActiveLoans,
                mt.LoanPeriodDays,
                mt.MaxRenewals,
                ISNULL(activeStats.CurrentBorrowedCount, 0) AS CurrentBorrowedCount,
                ISNULL(activeStats.OverdueCount, 0) AS OverdueCount
            FROM dbo.Members m
            INNER JOIN dbo.MemberTypes mt ON mt.MemberTypeId = m.MemberTypeId
            OUTER APPLY (
                SELECT
                    COUNT(*) AS CurrentBorrowedCount,
                    SUM(CASE WHEN li.DueAt < SYSDATETIME() THEN 1 ELSE 0 END) AS OverdueCount
                FROM dbo.Loans l
                INNER JOIN dbo.LoanItems li ON li.LoanId = l.LoanId
                WHERE l.MemberId = m.MemberId
                  AND l.LoanStatus = 'Active'
                  AND li.ItemStatus = 'Borrowed'
            ) activeStats
            WHERE m.MemberId = @MemberId;

            SELECT DISTINCT bc.BookId
            FROM dbo.Loans l
            INNER JOIN dbo.LoanItems li ON li.LoanId = l.LoanId
            INNER JOIN dbo.BookCopies bc ON bc.BookCopyId = li.BookCopyId
            WHERE l.MemberId = @MemberId
              AND l.LoanStatus = 'Active'
              AND li.ItemStatus = 'Borrowed';
            """;

        using var multi = await connection.QueryMultipleAsync(sql, new { MemberId = memberId });
        var member = await multi.ReadFirstOrDefaultAsync<MemberBorrowLookupDTO>();
        if (member is null)
            return null;

        member.ActiveBorrowedBookIds = (await multi.ReadAsync<int>()).AsList();
        return member;
    }

    public async Task<BookCopyBorrowLookupDTO?> GetBookCopyByBarcodeAsync(string barcode)
    {
        using var connection = _dbHelper.GetConnection();

        const string sql = """
            SELECT
                bc.BookCopyId,
                bc.BookId,
                bc.Barcode,
                b.Title AS BookTitle,
                b.ISBN,
                ISNULL(STUFF((
                    SELECT N', ' + a.AuthorName
                    FROM dbo.BookAuthors ba
                    INNER JOIN dbo.Authors a ON a.AuthorId = ba.AuthorId
                    WHERE ba.BookId = b.BookId
                    ORDER BY ba.AuthorOrder, a.AuthorName
                    FOR XML PATH(''), TYPE
                ).value('.', 'NVARCHAR(MAX)'), 1, 2, N''), N'') AS AuthorsText,
                b.IsActive AS BookIsActive,
                bc.CopyCondition,
                bc.CopyStatus,
                bc.LocationId,
                loc.LocationName,
                loc.Floor,
                loc.Room,
                loc.Shelf
            FROM dbo.BookCopies bc
            INNER JOIN dbo.Books b ON b.BookId = bc.BookId
            LEFT JOIN dbo.Locations loc ON loc.LocationId = bc.LocationId
            WHERE bc.Barcode = @Barcode;
            """;

        return await connection.QueryFirstOrDefaultAsync<BookCopyBorrowLookupDTO>(sql, new { Barcode = barcode });
    }

    public async Task<IReadOnlyList<BookCopyBorrowLookupDTO>> SearchAvailableBookCopiesAsync(
        string? keyword,
        int limit = 20)
    {
        using var connection = _dbHelper.GetConnection();

        const string sql = """
            SELECT TOP (@Limit)
                bc.BookCopyId,
                bc.BookId,
                bc.Barcode,
                b.Title AS BookTitle,
                b.ISBN,
                ISNULL(STUFF((
                    SELECT N', ' + a.AuthorName
                    FROM dbo.BookAuthors ba
                    INNER JOIN dbo.Authors a ON a.AuthorId = ba.AuthorId
                    WHERE ba.BookId = b.BookId
                    ORDER BY ba.AuthorOrder, a.AuthorName
                    FOR XML PATH(''), TYPE
                ).value('.', 'NVARCHAR(MAX)'), 1, 2, N''), N'') AS AuthorsText,
                b.IsActive AS BookIsActive,
                bc.CopyCondition,
                bc.CopyStatus,
                bc.LocationId,
                loc.LocationName,
                loc.Floor,
                loc.Room,
                loc.Shelf
            FROM dbo.BookCopies bc
            INNER JOIN dbo.Books b ON b.BookId = bc.BookId
            LEFT JOIN dbo.Locations loc ON loc.LocationId = bc.LocationId
            WHERE bc.CopyStatus = @AvailableStatus
              AND b.IsActive = 1
              AND (@Keyword IS NULL OR (
                    bc.Barcode LIKE N'%' + @Keyword + N'%'
                 OR b.Title LIKE N'%' + @Keyword + N'%'
                 OR b.ISBN LIKE N'%' + @Keyword + N'%'
              ))
            ORDER BY
                CASE WHEN bc.Barcode = @Keyword THEN 0 ELSE 1 END,
                b.Title ASC,
                bc.Barcode ASC;
            """;

        return (await connection.QueryAsync<BookCopyBorrowLookupDTO>(sql, new
        {
            AvailableStatus = DatabaseConstant.BOOKCOPIES_COPYSTATUS_AVAILABLE,
            Keyword = keyword,
            Limit = limit
        })).AsList();
    }

    public async Task<(int LoanId, string LoanCode)> CreateLoanAsync(
        int memberId,
        int? employeeId,
        string? notes,
        IReadOnlyList<(int BookCopyId, DateTime DueAt, string? Notes)> items)
    {
        using var connection = _dbHelper.GetConnection();
        await connection.OpenAsync();
        using var transaction = connection.BeginTransaction();

        try
        {
            // Kiểm tra không mượn trùng cùng đầu sách (BookId) trong cùng phiếu hoặc với sách độc giả đang giữ
            var requestedCopyIds = items.Select(i => i.BookCopyId).ToList();
            const string copiesInfoSql = """
                SELECT bc.BookCopyId, bc.BookId, bc.Barcode, b.Title
                FROM dbo.BookCopies bc
                INNER JOIN dbo.Books b ON b.BookId = bc.BookId
                WHERE bc.BookCopyId IN @CopyIds;
                """;

            var copyInfos = (await connection.QueryAsync<(int BookCopyId, int BookId, string Barcode, string Title)>(
                copiesInfoSql,
                new { CopyIds = requestedCopyIds },
                transaction)).AsList();

            if (copyInfos.Count != requestedCopyIds.Count)
                throw new InvalidOperationException("Một hoặc nhiều bản sao sách không tồn tại trong hệ thống.");

            var seenBookIds = new HashSet<int>();
            foreach (var info in copyInfos)
            {
                if (!seenBookIds.Add(info.BookId))
                    throw new InvalidOperationException(
                        $"Không thể mượn cùng lúc 2 bản sao của cùng đầu sách \"{info.Title}\".");
            }

            const string memberHoldingBookSql = """
                SELECT TOP 1 b.Title
                FROM dbo.Loans l
                INNER JOIN dbo.LoanItems li ON li.LoanId = l.LoanId
                INNER JOIN dbo.BookCopies bc ON bc.BookCopyId = li.BookCopyId
                INNER JOIN dbo.Books b ON b.BookId = bc.BookId
                WHERE l.MemberId = @MemberId
                  AND l.LoanStatus = @ActiveStatus
                  AND li.ItemStatus = @BorrowedStatus
                  AND bc.BookId IN @BookIds;
                """;

            var duplicateTitle = await connection.QueryFirstOrDefaultAsync<string?>(memberHoldingBookSql, new
            {
                MemberId = memberId,
                ActiveStatus = DatabaseConstant.LOANS_LOANSTATUS_ACTIVE,
                BorrowedStatus = DatabaseConstant.LOANITEMS_ITEMSTATUS_BORROWED,
                BookIds = seenBookIds.ToList()
            }, transaction);

            if (!string.IsNullOrWhiteSpace(duplicateTitle))
                throw new InvalidOperationException(
                    $"Độc giả hiện đang mượn một bản sao khác của đầu sách \"{duplicateTitle}\", không thể mượn trùng cùng đầu sách.");

            // Sinh mã phiếu mượn tuần tự dạng LN000001 (khóa nhẹ tránh trùng khi đồng thời)
            const string nextCodeSql = """
                SELECT ISNULL(MAX(
                    CASE
                        WHEN LoanCode LIKE 'LN%' AND ISNUMERIC(SUBSTRING(LoanCode, 3, 20)) = 1
                        THEN TRY_CAST(SUBSTRING(LoanCode, 3, 20) AS INT)
                        ELSE 0
                    END
                ), 0)
                FROM dbo.Loans WITH (UPDLOCK, HOLDLOCK);
                """;

            var maxNumber = await connection.ExecuteScalarAsync<int>(nextCodeSql, transaction: transaction);
            var loanCode = $"LN{maxNumber + 1:D6}";

            const string insertLoanSql = """
                INSERT INTO dbo.Loans (LoanCode, MemberId, EmployeeId, BorrowedAt, LoanStatus, Notes)
                OUTPUT INSERTED.LoanId
                VALUES (@LoanCode, @MemberId, @EmployeeId, SYSDATETIME(), @LoanStatus, @Notes);
                """;

            var loanId = await connection.ExecuteScalarAsync<int>(insertLoanSql, new
            {
                LoanCode = loanCode,
                MemberId = memberId,
                EmployeeId = employeeId,
                LoanStatus = DatabaseConstant.LOANS_LOANSTATUS_ACTIVE,
                Notes = notes
            }, transaction);

            const string markCopyOnLoanSql = """
                UPDATE bc
                SET bc.CopyStatus = @OnLoanStatus
                FROM dbo.BookCopies bc
                INNER JOIN dbo.Books b ON b.BookId = bc.BookId
                WHERE bc.BookCopyId = @BookCopyId
                  AND bc.CopyStatus = @AvailableStatus
                  AND b.IsActive = 1;
                """;

            const string insertItemSql = """
                INSERT INTO dbo.LoanItems (LoanId, BookCopyId, DueAt, ReturnedAt, ItemStatus, ReturnCondition, Notes)
                VALUES (@LoanId, @BookCopyId, @DueAt, NULL, @BorrowedStatus, NULL, @Notes);
                """;

            foreach (var item in items)
            {
                var affected = await connection.ExecuteAsync(markCopyOnLoanSql, new
                {
                    BookCopyId = item.BookCopyId,
                    OnLoanStatus = DatabaseConstant.BOOKCOPIES_COPYSTATUS_ONLOAN,
                    AvailableStatus = DatabaseConstant.BOOKCOPIES_COPYSTATUS_AVAILABLE
                }, transaction);

                if (affected == 0)
                    throw new InvalidOperationException(
                        $"Bản sao #{item.BookCopyId} hiện không còn ở trạng thái sẵn sàng để mượn. Vui lòng kiểm tra lại danh sách sách.");

                await connection.ExecuteAsync(insertItemSql, new
                {
                    LoanId = loanId,
                    BookCopyId = item.BookCopyId,
                    DueAt = item.DueAt,
                    BorrowedStatus = DatabaseConstant.LOANITEMS_ITEMSTATUS_BORROWED,
                    Notes = item.Notes
                }, transaction);
            }

            transaction.Commit();
            return (loanId, loanCode);
        }
        catch
        {
            transaction.Rollback();
            throw;
        }
    }

    public async Task<ReturnItemPageDTO> GetReturnItemsPageAsync(
        string? tab,
        string? keyword,
        int page,
        int pageSize)
    {
        using var connection = _dbHelper.GetConnection();

        var normalizedTab = string.IsNullOrWhiteSpace(tab) ? "borrowed" : tab.Trim().ToLowerInvariant();
        var tabCondition = normalizedTab switch
        {
            "overdue" => "li.ItemStatus = 'Borrowed' AND li.DueAt < SYSDATETIME()",
            "history" => "li.ItemStatus IN ('Returned', 'Lost')",
            "all" => "1 = 1",
            _ => "li.ItemStatus = 'Borrowed'"
        };

        var orderBySql = normalizedTab == "history"
            ? "ORDER BY li.ReturnedAt DESC, li.LoanItemId DESC"
            : "ORDER BY CASE WHEN li.ItemStatus = 'Borrowed' THEN 0 ELSE 1 END, li.DueAt ASC, li.LoanItemId ASC";

        var whereSql = $"""
            WHERE {tabCondition}
              AND (@Keyword IS NULL OR (
                    bc.Barcode LIKE N'%' + @Keyword + N'%'
                 OR b.Title LIKE N'%' + @Keyword + N'%'
                 OR m.FullName LIKE N'%' + @Keyword + N'%'
                 OR m.MemberCode LIKE N'%' + @Keyword + N'%'
                 OR l.LoanCode LIKE N'%' + @Keyword + N'%'
              ))
            """;

        var sql = $"""
            SELECT
                ISNULL(SUM(CASE WHEN ItemStatus = 'Borrowed' THEN 1 ELSE 0 END), 0) AS BorrowedCount,
                ISNULL(SUM(CASE WHEN ItemStatus = 'Borrowed' AND DueAt < SYSDATETIME() THEN 1 ELSE 0 END), 0) AS OverdueCount,
                ISNULL(SUM(CASE WHEN ItemStatus = 'Returned' AND CAST(ReturnedAt AS DATE) = CAST(SYSDATETIME() AS DATE) THEN 1 ELSE 0 END), 0) AS ReturnedTodayCount
            FROM dbo.LoanItems;

            SELECT COUNT(*)
            FROM dbo.LoanItems li
            INNER JOIN dbo.Loans l ON l.LoanId = li.LoanId
            INNER JOIN dbo.Members m ON m.MemberId = l.MemberId
            INNER JOIN dbo.BookCopies bc ON bc.BookCopyId = li.BookCopyId
            INNER JOIN dbo.Books b ON b.BookId = bc.BookId
            {whereSql};

            {LoanItemSelectSql}
            {whereSql}
            {orderBySql}
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """;

        using var multi = await connection.QueryMultipleAsync(sql, new
        {
            Keyword = keyword,
            Offset = (long)(page - 1) * pageSize,
            PageSize = pageSize
        });

        var stats = await multi.ReadSingleAsync<(int BorrowedCount, int OverdueCount, int ReturnedTodayCount)>();
        var totalCount = await multi.ReadSingleAsync<int>();
        var items = (await multi.ReadAsync<LoanItemDTO>()).AsList();

        return new ReturnItemPageDTO
        {
            Items = items,
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount,
            BorrowedCount = stats.BorrowedCount,
            OverdueCount = stats.OverdueCount,
            ReturnedTodayCount = stats.ReturnedTodayCount
        };
    }

    public async Task<LoanItemDTO?> GetLoanItemAsync(int loanItemId)
    {
        using var connection = _dbHelper.GetConnection();

        var sql = $"""
            {LoanItemSelectSql}
            WHERE li.LoanItemId = @LoanItemId;
            """;

        return await connection.QueryFirstOrDefaultAsync<LoanItemDTO>(sql, new { LoanItemId = loanItemId });
    }

    public async Task<(int LoanId, string NewCopyStatus)> ReturnItemAsync(
        int loanItemId,
        string returnCondition,
        string? notes,
        bool markWithdrawnIfDamaged = false)
    {
        using var connection = _dbHelper.GetConnection();
        await connection.OpenAsync();
        using var transaction = connection.BeginTransaction();

        try
        {
            const string getItemSql = """
                SELECT LoanId, BookCopyId
                FROM dbo.LoanItems WITH (UPDLOCK)
                WHERE LoanItemId = @LoanItemId
                  AND ItemStatus = @BorrowedStatus
                  AND ReturnedAt IS NULL;
                """;

            var row = await connection.QueryFirstOrDefaultAsync<(int LoanId, int BookCopyId)?>(getItemSql, new
            {
                LoanItemId = loanItemId,
                BorrowedStatus = DatabaseConstant.LOANITEMS_ITEMSTATUS_BORROWED
            }, transaction);

            if (row is null)
                throw new InvalidOperationException("Dòng mượn này không tồn tại hoặc đã được xử lý trả trước đó.");

            var isWithdrawn = markWithdrawnIfDamaged
                && returnCondition == DatabaseConstant.LOANITEMS_RETURNCONDITION_DAMAGED;
            var newCopyStatus = isWithdrawn
                ? DatabaseConstant.BOOKCOPIES_COPYSTATUS_WITHDRAWN
                : DatabaseConstant.BOOKCOPIES_COPYSTATUS_AVAILABLE;

            var effectiveItemNote = isWithdrawn
                ? string.IsNullOrWhiteSpace(notes)
                    ? "Hư hỏng khi trả — chuyển chờ bảo trì/ngừng lưu thông."
                    : $"{notes} (Chuyển chờ bảo trì)"
                : notes;

            const string updateItemSql = """
                UPDATE dbo.LoanItems
                SET ItemStatus = @ReturnedStatus,
                    ReturnedAt = SYSDATETIME(),
                    ReturnCondition = @ReturnCondition,
                    Notes = CASE
                        WHEN @Notes IS NULL THEN Notes
                        WHEN Notes IS NULL OR LTRIM(RTRIM(Notes)) = N'' THEN LEFT(@Notes, 500)
                        ELSE LEFT(Notes + N' | ' + @Notes, 500)
                    END
                WHERE LoanItemId = @LoanItemId
                  AND ItemStatus = @BorrowedStatus
                  AND ReturnedAt IS NULL;
                """;

            await connection.ExecuteAsync(updateItemSql, new
            {
                LoanItemId = loanItemId,
                ReturnedStatus = DatabaseConstant.LOANITEMS_ITEMSTATUS_RETURNED,
                BorrowedStatus = DatabaseConstant.LOANITEMS_ITEMSTATUS_BORROWED,
                ReturnCondition = returnCondition,
                Notes = effectiveItemNote
            }, transaction);

            const string updateCopySql = """
                UPDATE dbo.BookCopies
                SET CopyStatus = @NewCopyStatus,
                    CopyCondition = @ReturnCondition,
                    Notes = CASE
                        WHEN @IsWithdrawn = 1 AND @Notes IS NOT NULL THEN LEFT(@Notes, 500)
                        ELSE Notes
                    END
                WHERE BookCopyId = @BookCopyId;
                """;

            await connection.ExecuteAsync(updateCopySql, new
            {
                BookCopyId = row.Value.BookCopyId,
                NewCopyStatus = newCopyStatus,
                ReturnCondition = returnCondition,
                IsWithdrawn = isWithdrawn ? 1 : 0,
                Notes = effectiveItemNote
            }, transaction);

            await TryCompleteLoanAsync(connection, transaction, row.Value.LoanId);

            transaction.Commit();
            return (row.Value.LoanId, newCopyStatus);
        }
        catch
        {
            transaction.Rollback();
            throw;
        }
    }

    public async Task<int> ReturnAllItemsInLoanAsync(int loanId, string returnCondition, string? notes)
    {
        using var connection = _dbHelper.GetConnection();
        await connection.OpenAsync();
        using var transaction = connection.BeginTransaction();

        try
        {
            const string getBorrowedSql = """
                SELECT LoanItemId, BookCopyId
                FROM dbo.LoanItems WITH (UPDLOCK)
                WHERE LoanId = @LoanId
                  AND ItemStatus = @BorrowedStatus
                  AND ReturnedAt IS NULL;
                """;

            var rows = (await connection.QueryAsync<(int LoanItemId, int BookCopyId)>(getBorrowedSql, new
            {
                LoanId = loanId,
                BorrowedStatus = DatabaseConstant.LOANITEMS_ITEMSTATUS_BORROWED
            }, transaction)).AsList();

            if (rows.Count == 0)
                throw new InvalidOperationException("Phiếu mượn này không còn bản sao nào đang mượn để trả.");

            const string updateItemsSql = """
                UPDATE dbo.LoanItems
                SET ItemStatus = @ReturnedStatus,
                    ReturnedAt = SYSDATETIME(),
                    ReturnCondition = @ReturnCondition,
                    Notes = CASE
                        WHEN @Notes IS NULL THEN Notes
                        WHEN Notes IS NULL OR LTRIM(RTRIM(Notes)) = N'' THEN LEFT(@Notes, 500)
                        ELSE LEFT(Notes + N' | ' + @Notes, 500)
                    END
                WHERE LoanId = @LoanId
                  AND ItemStatus = @BorrowedStatus
                  AND ReturnedAt IS NULL;
                """;

            await connection.ExecuteAsync(updateItemsSql, new
            {
                LoanId = loanId,
                ReturnedStatus = DatabaseConstant.LOANITEMS_ITEMSTATUS_RETURNED,
                BorrowedStatus = DatabaseConstant.LOANITEMS_ITEMSTATUS_BORROWED,
                ReturnCondition = returnCondition,
                Notes = notes
            }, transaction);

            var copyIds = rows.Select(r => r.BookCopyId).Distinct().ToList();
            const string updateCopiesSql = """
                UPDATE dbo.BookCopies
                SET CopyStatus = @AvailableStatus,
                    CopyCondition = @ReturnCondition
                WHERE BookCopyId IN @CopyIds;
                """;

            await connection.ExecuteAsync(updateCopiesSql, new
            {
                CopyIds = copyIds,
                AvailableStatus = DatabaseConstant.BOOKCOPIES_COPYSTATUS_AVAILABLE,
                ReturnCondition = returnCondition
            }, transaction);

            await TryCompleteLoanAsync(connection, transaction, loanId);

            transaction.Commit();
            return rows.Count;
        }
        catch
        {
            transaction.Rollback();
            throw;
        }
    }

    public async Task<int> MarkItemLostAsync(int loanItemId, string? notes)
    {
        using var connection = _dbHelper.GetConnection();
        await connection.OpenAsync();
        using var transaction = connection.BeginTransaction();

        try
        {
            const string getItemSql = """
                SELECT LoanId, BookCopyId
                FROM dbo.LoanItems WITH (UPDLOCK)
                WHERE LoanItemId = @LoanItemId
                  AND ItemStatus = @BorrowedStatus
                  AND ReturnedAt IS NULL;
                """;

            var row = await connection.QueryFirstOrDefaultAsync<(int LoanId, int BookCopyId)?>(getItemSql, new
            {
                LoanItemId = loanItemId,
                BorrowedStatus = DatabaseConstant.LOANITEMS_ITEMSTATUS_BORROWED
            }, transaction);

            if (row is null)
                throw new InvalidOperationException("Dòng mượn này không tồn tại hoặc đã được xử lý trước đó.");

            const string updateItemSql = """
                UPDATE dbo.LoanItems
                SET ItemStatus = @LostStatus,
                    ReturnedAt = SYSDATETIME(),
                    Notes = COALESCE(@Notes, Notes)
                WHERE LoanItemId = @LoanItemId
                  AND ItemStatus = @BorrowedStatus
                  AND ReturnedAt IS NULL;
                """;

            await connection.ExecuteAsync(updateItemSql, new
            {
                LoanItemId = loanItemId,
                LostStatus = DatabaseConstant.LOANITEMS_ITEMSTATUS_LOST,
                BorrowedStatus = DatabaseConstant.LOANITEMS_ITEMSTATUS_BORROWED,
                Notes = notes
            }, transaction);

            const string updateCopySql = """
                UPDATE dbo.BookCopies
                SET CopyStatus = @LostStatus,
                    Notes = COALESCE(@Notes, Notes)
                WHERE BookCopyId = @BookCopyId;
                """;

            await connection.ExecuteAsync(updateCopySql, new
            {
                BookCopyId = row.Value.BookCopyId,
                LostStatus = DatabaseConstant.BOOKCOPIES_COPYSTATUS_LOST,
                Notes = notes
            }, transaction);

            await TryCompleteLoanAsync(connection, transaction, row.Value.LoanId);

            transaction.Commit();
            return row.Value.LoanId;
        }
        catch
        {
            transaction.Rollback();
            throw;
        }
    }

    public async Task<DateTime> RenewItemAsync(int loanItemId, int extendDays, int newRenewalNumber, string? notes)
    {
        using var connection = _dbHelper.GetConnection();
        await connection.OpenAsync();
        using var transaction = connection.BeginTransaction();

        try
        {
            const string getDueSql = """
                SELECT DueAt
                FROM dbo.LoanItems WITH (UPDLOCK)
                WHERE LoanItemId = @LoanItemId
                  AND ItemStatus = @BorrowedStatus
                  AND ReturnedAt IS NULL;
                """;

            var currentDueAt = await connection.QueryFirstOrDefaultAsync<DateTime?>(getDueSql, new
            {
                LoanItemId = loanItemId,
                BorrowedStatus = DatabaseConstant.LOANITEMS_ITEMSTATUS_BORROWED
            }, transaction);

            if (currentDueAt is null)
                throw new InvalidOperationException("Bản sao này không còn ở trạng thái đang mượn để gia hạn.");

            var newDueAt = currentDueAt.Value.Date.AddDays(extendDays).AddHours(23).AddMinutes(59).AddSeconds(59);
            var renewalEntry = string.IsNullOrWhiteSpace(notes)
                ? $"[Gia hạn #{newRenewalNumber} đến {newDueAt:dd/MM/yyyy}]"
                : $"[Gia hạn #{newRenewalNumber} đến {newDueAt:dd/MM/yyyy}: {notes}]";

            const string updateSql = """
                UPDATE dbo.LoanItems
                SET DueAt = @NewDueAt,
                    Notes = CASE
                        WHEN Notes IS NULL OR LTRIM(RTRIM(Notes)) = N'' THEN LEFT(@RenewalEntry, 500)
                        ELSE LEFT(Notes + N' ' + @RenewalEntry, 500)
                    END
                WHERE LoanItemId = @LoanItemId
                  AND ItemStatus = @BorrowedStatus
                  AND ReturnedAt IS NULL;
                """;

            var affected = await connection.ExecuteAsync(updateSql, new
            {
                LoanItemId = loanItemId,
                NewDueAt = newDueAt,
                RenewalEntry = renewalEntry,
                BorrowedStatus = DatabaseConstant.LOANITEMS_ITEMSTATUS_BORROWED
            }, transaction);

            if (affected == 0)
                throw new InvalidOperationException("Không thể gia hạn dòng mượn sách này.");

            transaction.Commit();
            return newDueAt;
        }
        catch
        {
            transaction.Rollback();
            throw;
        }
    }

    public async Task<bool> CancelLoanAsync(int loanId, string? reason)
    {
        using var connection = _dbHelper.GetConnection();
        await connection.OpenAsync();
        using var transaction = connection.BeginTransaction();

        try
        {
            const string checkLoanSql = """
                SELECT LoanStatus
                FROM dbo.Loans WITH (UPDLOCK)
                WHERE LoanId = @LoanId;
                """;

            var currentStatus = await connection.QueryFirstOrDefaultAsync<string?>(checkLoanSql, new { LoanId = loanId }, transaction);
            if (currentStatus is null)
                throw new KeyNotFoundException("Không tìm thấy phiếu mượn.");

            if (currentStatus != DatabaseConstant.LOANS_LOANSTATUS_ACTIVE)
                throw new InvalidOperationException("Chỉ có thể hủy phiếu mượn đang hoạt động.");

            const string hasProcessedItemsSql = """
                SELECT COUNT(*)
                FROM dbo.LoanItems
                WHERE LoanId = @LoanId
                  AND ItemStatus <> @BorrowedStatus;
                """;

            var processedCount = await connection.ExecuteScalarAsync<int>(hasProcessedItemsSql, new
            {
                LoanId = loanId,
                BorrowedStatus = DatabaseConstant.LOANITEMS_ITEMSTATUS_BORROWED
            }, transaction);

            if (processedCount > 0)
                throw new InvalidOperationException("Không thể hủy phiếu mượn đã có sách được trả hoặc báo mất.");

            // Lưu vết danh sách mã vạch đã hủy vào Loans.Notes trước khi xóa dòng LoanItems
            const string barcodesSql = """
                SELECT bc.Barcode
                FROM dbo.LoanItems li
                INNER JOIN dbo.BookCopies bc ON bc.BookCopyId = li.BookCopyId
                WHERE li.LoanId = @LoanId
                ORDER BY li.LoanItemId;
                """;

            var barcodes = (await connection.QueryAsync<string>(barcodesSql, new { LoanId = loanId }, transaction)).AsList();
            var auditNote = barcodes.Count > 0
                ? $"[Hủy phiếu — Hoàn kho: {string.Join(", ", barcodes)}" + (string.IsNullOrWhiteSpace(reason) ? "]" : $" | Lý do: {reason}]")
                : string.IsNullOrWhiteSpace(reason) ? "[Hủy phiếu]" : $"[Hủy phiếu | Lý do: {reason}]";

            const string releaseCopiesSql = """
                UPDATE bc
                SET bc.CopyStatus = @AvailableStatus
                FROM dbo.BookCopies bc
                INNER JOIN dbo.LoanItems li ON li.BookCopyId = bc.BookCopyId
                WHERE li.LoanId = @LoanId
                  AND bc.CopyStatus = @OnLoanStatus;
                """;

            await connection.ExecuteAsync(releaseCopiesSql, new
            {
                LoanId = loanId,
                AvailableStatus = DatabaseConstant.BOOKCOPIES_COPYSTATUS_AVAILABLE,
                OnLoanStatus = DatabaseConstant.BOOKCOPIES_COPYSTATUS_ONLOAN
            }, transaction);

            // Xóa các dòng chi tiết chưa phát sinh trả/mất để giải phóng UX_LoanItems_ActiveCopy
            const string deleteItemsSql = "DELETE FROM dbo.LoanItems WHERE LoanId = @LoanId;";
            await connection.ExecuteAsync(deleteItemsSql, new { LoanId = loanId }, transaction);

            const string cancelLoanSql = """
                UPDATE dbo.Loans
                SET LoanStatus = @CancelledStatus,
                    Notes = CASE
                        WHEN Notes IS NULL OR LTRIM(RTRIM(Notes)) = N'' THEN LEFT(@AuditNote, 500)
                        ELSE LEFT(Notes + N' ' + @AuditNote, 500)
                    END
                WHERE LoanId = @LoanId;
                """;

            await connection.ExecuteAsync(cancelLoanSql, new
            {
                LoanId = loanId,
                CancelledStatus = DatabaseConstant.LOANS_LOANSTATUS_CANCELLED,
                AuditNote = auditNote
            }, transaction);

            transaction.Commit();
            return true;
        }
        catch
        {
            transaction.Rollback();
            throw;
        }
    }

    public async Task<DashboardSummaryDTO> GetDashboardSummaryAsync()
    {
        using var connection = _dbHelper.GetConnection();

        var sql = $"""
            SELECT
                (SELECT COUNT(*) FROM dbo.Books WHERE IsActive = 1) AS TotalActiveBooks,
                (SELECT COUNT(*) FROM dbo.BookCopies) AS TotalCopies,
                (SELECT COUNT(*) FROM dbo.BookCopies WHERE CopyStatus = 'Available') AS AvailableCopies,
                (SELECT COUNT(*) FROM dbo.Members WHERE MemberStatus = 'Active') AS TotalActiveMembers,
                (SELECT COUNT(*) FROM dbo.Loans WHERE LoanStatus = 'Active') AS ActiveLoansCount,
                (SELECT COUNT(*) FROM dbo.LoanItems WHERE ItemStatus = 'Borrowed') AS BorrowedItemsCount,
                (SELECT COUNT(*) FROM dbo.LoanItems WHERE ItemStatus = 'Borrowed' AND DueAt < SYSDATETIME()) AS OverdueItemsCount,
                (SELECT COUNT(*) FROM dbo.LoanItems WHERE ItemStatus = 'Returned' AND CAST(ReturnedAt AS DATE) = CAST(SYSDATETIME() AS DATE)) AS ReturnedTodayCount,
                (SELECT COUNT(*) FROM dbo.LoanItems li INNER JOIN dbo.Loans l ON l.LoanId = li.LoanId WHERE CAST(l.BorrowedAt AS DATE) = CAST(SYSDATETIME() AS DATE) AND l.LoanStatus <> 'Cancelled') AS BorrowedTodayCount;

            SELECT TOP 6 *
            FROM (
                {LoanItemSelectSql}
                WHERE li.ItemStatus = 'Borrowed'
                  AND li.DueAt <= DATEADD(DAY, 3, SYSDATETIME())
            ) urgent
            ORDER BY urgent.DueAt ASC, urgent.LoanItemId ASC;
            """;

        using var multi = await connection.QueryMultipleAsync(sql);
        var kpi = await multi.ReadSingleAsync<dynamic>();
        var urgentItems = (await multi.ReadAsync<LoanItemDTO>()).AsList();

        return new DashboardSummaryDTO
        {
            TotalActiveBooks = (int)kpi.TotalActiveBooks,
            TotalCopies = (int)kpi.TotalCopies,
            AvailableCopies = (int)kpi.AvailableCopies,
            TotalActiveMembers = (int)kpi.TotalActiveMembers,
            ActiveLoansCount = (int)kpi.ActiveLoansCount,
            BorrowedItemsCount = (int)kpi.BorrowedItemsCount,
            OverdueItemsCount = (int)kpi.OverdueItemsCount,
            ReturnedTodayCount = (int)kpi.ReturnedTodayCount,
            BorrowedTodayCount = (int)kpi.BorrowedTodayCount,
            UrgentItems = urgentItems
        };
    }

    private static async Task TryCompleteLoanAsync(
        System.Data.IDbConnection connection,
        System.Data.IDbTransaction transaction,
        int loanId)
    {
        const string remainingSql = """
            SELECT COUNT(*)
            FROM dbo.LoanItems
            WHERE LoanId = @LoanId
              AND ItemStatus = @BorrowedStatus;
            """;

        var remaining = await connection.ExecuteScalarAsync<int>(remainingSql, new
        {
            LoanId = loanId,
            BorrowedStatus = DatabaseConstant.LOANITEMS_ITEMSTATUS_BORROWED
        }, transaction);

        if (remaining == 0)
        {
            const string completeLoanSql = """
                UPDATE dbo.Loans
                SET LoanStatus = @CompletedStatus
                WHERE LoanId = @LoanId
                  AND LoanStatus = @ActiveStatus;
                """;

            await connection.ExecuteAsync(completeLoanSql, new
            {
                LoanId = loanId,
                CompletedStatus = DatabaseConstant.LOANS_LOANSTATUS_COMPLETED,
                ActiveStatus = DatabaseConstant.LOANS_LOANSTATUS_ACTIVE
            }, transaction);
        }
    }
}
