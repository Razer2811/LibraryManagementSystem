using Dapper;
using SLib23T1080033.DataLayer.Interfaces;
using SLib23T1080033.Models.Constant;
using SLib23T1080033.Models.DTOs;
using SLib23T1080033.Models.Entities;

namespace SLib23T1080033.DataLayer.SQLServer;

public class BookCopyRepository : IBookCopyRepository
{
    private readonly DbHelper _dbHelper;

    public BookCopyRepository(DbHelper dbHelper)
    {
        _dbHelper = dbHelper;
    }

    public async Task<BookCopyPageDTO> GetPageAsync(
        int bookId,
        string? barcode,
        int? locationId,
        string? status,
        int page,
        int pageSize)
    {
        using var connection = _dbHelper.GetConnection();

        const string sql = """
            SELECT COUNT(*)
            FROM BookCopies bc
            WHERE bc.BookId = @BookId
              AND (@Barcode IS NULL OR bc.Barcode LIKE '%' + @Barcode + '%')
              AND (@LocationId IS NULL OR bc.LocationId = @LocationId)
              AND (@Status IS NULL OR bc.CopyStatus = @Status);

            SELECT
                bc.*,
                b.Title AS BookTitle,
                l.LocationCode,
                l.LocationName,
                l.Floor,
                l.Room,
                l.Shelf
            FROM BookCopies bc
            INNER JOIN Books b ON b.BookId = bc.BookId
            LEFT JOIN Locations l ON l.LocationId = bc.LocationId
            WHERE bc.BookId = @BookId
              AND (@Barcode IS NULL OR bc.Barcode LIKE '%' + @Barcode + '%')
              AND (@LocationId IS NULL OR bc.LocationId = @LocationId)
              AND (@Status IS NULL OR bc.CopyStatus = @Status)
            ORDER BY bc.BookCopyId DESC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """;

        using var results = await connection.QueryMultipleAsync(sql, new
        {
            BookId = bookId,
            Barcode = barcode,
            LocationId = locationId,
            Status = status,
            Offset = (long)(page - 1) * pageSize,
            PageSize = pageSize
        });

        var totalCount = await results.ReadSingleAsync<int>();
        var items = (await results.ReadAsync<BookCopyDTO>()).AsList();

        return new BookCopyPageDTO
        {
            Items = items,
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount
        };
    }

    public async Task<BookCopyDTO?> GetAsync(int id)
    {
        using var connection = _dbHelper.GetConnection();

        const string sql = """
            SELECT
                bc.*,
                b.Title AS BookTitle,
                l.LocationCode,
                l.LocationName,
                l.Floor,
                l.Room,
                l.Shelf
            FROM BookCopies bc
            INNER JOIN Books b ON b.BookId = bc.BookId
            LEFT JOIN Locations l ON l.LocationId = bc.LocationId
            WHERE bc.BookCopyId = @Id
            """;

        return await connection.QueryFirstOrDefaultAsync<BookCopyDTO>(sql, new { Id = id });
    }

    public async Task<IReadOnlyList<BookCopyDTO>> ListByBookAsync(int bookId)
    {
        using var connection = _dbHelper.GetConnection();

        const string sql = """
            SELECT
                bc.*,
                b.Title AS BookTitle,
                l.LocationCode,
                l.LocationName,
                l.Floor,
                l.Room,
                l.Shelf
            FROM BookCopies bc
            INNER JOIN Books b ON b.BookId = bc.BookId
            LEFT JOIN Locations l ON l.LocationId = bc.LocationId
            WHERE bc.BookId = @BookId
            ORDER BY bc.BookCopyId ASC
            """;

        return (await connection.QueryAsync<BookCopyDTO>(sql, new { BookId = bookId })).AsList();
    }

    public async Task<int> AddAsync(BookCopy copy)
    {
        using var connection = _dbHelper.GetConnection();

        const string sql = """
            INSERT INTO BookCopies
                (BookId, Barcode, LocationId, AcquisitionDate, AcquisitionPrice,
                 CopyCondition, CopyStatus, Notes)
            OUTPUT INSERTED.BookCopyId
            VALUES
                (@BookId, @Barcode, @LocationId, @AcquisitionDate, @AcquisitionPrice,
                 @CopyCondition, @CopyStatus, @Notes)
            """;

        return await connection.ExecuteScalarAsync<int>(sql, copy);
    }

    public async Task<int> AddBatchAsync(IReadOnlyList<BookCopy> copies)
    {
        if (copies.Count == 0)
            return 0;

        using var connection = _dbHelper.GetConnection();
        await connection.OpenAsync();
        using var transaction = connection.BeginTransaction();

        try
        {
            const string sql = """
                INSERT INTO BookCopies
                    (BookId, Barcode, LocationId, AcquisitionDate, AcquisitionPrice,
                     CopyCondition, CopyStatus, Notes)
                VALUES
                    (@BookId, @Barcode, @LocationId, @AcquisitionDate, @AcquisitionPrice,
                     @CopyCondition, @CopyStatus, @Notes)
                """;

            var affected = await connection.ExecuteAsync(sql, copies, transaction);
            transaction.Commit();
            return affected;
        }
        catch
        {
            transaction.Rollback();
            throw;
        }
    }

    public async Task<IReadOnlyList<string>> GetBarcodesByPrefixAsync(string prefix)
    {
        using var connection = _dbHelper.GetConnection();

        const string sql = """
            SELECT Barcode
            FROM BookCopies
            WHERE Barcode LIKE @PrefixPattern
            """;

        return (await connection.QueryAsync<string>(
            sql,
            new { PrefixPattern = prefix + "%" })).AsList();
    }

    public async Task<int> UpdateInfoAsync(BookCopy copy)
    {
        using var connection = _dbHelper.GetConnection();

        // Chỉ cập nhật thông tin hành chính / nhập kho; không tự ý ghi đè CopyStatus hoặc BookId.
        const string sql = """
            UPDATE BookCopies
            SET Barcode = @Barcode,
                LocationId = @LocationId,
                AcquisitionDate = @AcquisitionDate,
                AcquisitionPrice = @AcquisitionPrice,
                Notes = @Notes
            WHERE BookCopyId = @BookCopyId
            """;

        return await connection.ExecuteAsync(sql, copy);
    }

    public async Task<int> UpdateLocationAsync(int id, int? locationId)
    {
        using var connection = _dbHelper.GetConnection();

        const string sql = """
            UPDATE BookCopies
            SET LocationId = @LocationId
            WHERE BookCopyId = @Id
            """;

        return await connection.ExecuteAsync(sql, new { Id = id, LocationId = locationId });
    }

    public async Task<int> UpdateLocationsBatchAsync(int bookId, IReadOnlyList<int> copyIds, int? locationId)
    {
        if (copyIds.Count == 0)
            return 0;

        using var connection = _dbHelper.GetConnection();

        const string sql = """
            UPDATE BookCopies
            SET LocationId = @LocationId
            WHERE BookId = @BookId
              AND BookCopyId IN @CopyIds
              AND CopyStatus NOT IN (@LostStatus, @WithdrawnStatus)
            """;

        return await connection.ExecuteAsync(sql, new
        {
            BookId = bookId,
            CopyIds = copyIds,
            LocationId = locationId,
            LostStatus = DatabaseConstant.BOOKCOPIES_COPYSTATUS_LOST,
            WithdrawnStatus = DatabaseConstant.BOOKCOPIES_COPYSTATUS_WITHDRAWN
        });
    }

    public async Task<int> UpdateConditionAsync(int id, string copyCondition, string? notes)
    {
        using var connection = _dbHelper.GetConnection();

        const string sql = """
            UPDATE BookCopies
            SET CopyCondition = @CopyCondition,
                Notes = COALESCE(@Notes, Notes)
            WHERE BookCopyId = @Id
            """;

        return await connection.ExecuteAsync(sql, new
        {
            Id = id,
            CopyCondition = copyCondition,
            Notes = notes
        });
    }

    public async Task<int> UpdateStatusAsync(int id, string currentStatus, string newStatus, string? notes = null)
    {
        using var connection = _dbHelper.GetConnection();

        const string sql = """
            UPDATE BookCopies
            SET CopyStatus = @NewStatus,
                Notes = COALESCE(@Notes, Notes)
            WHERE BookCopyId = @Id
              AND CopyStatus = @CurrentStatus
            """;

        return await connection.ExecuteAsync(sql, new
        {
            Id = id,
            CurrentStatus = currentStatus,
            NewStatus = newStatus,
            Notes = notes
        });
    }

    public async Task<int> DeleteAsync(int id)
    {
        using var connection = _dbHelper.GetConnection();

        const string sql = """
            DELETE FROM BookCopies
            WHERE BookCopyId = @Id
            """;

        return await connection.ExecuteAsync(sql, new { Id = id });
    }

    public async Task<bool> BarcodeExistsAsync(string barcode, int? exceptBookCopyId = null)
    {
        using var connection = _dbHelper.GetConnection();

        const string sql = """
            SELECT CAST(CASE WHEN EXISTS (
                SELECT 1
                FROM BookCopies
                WHERE Barcode = @Barcode
                  AND (@ExceptBookCopyId IS NULL OR BookCopyId <> @ExceptBookCopyId)
            ) THEN 1 ELSE 0 END AS BIT)
            """;

        return await connection.ExecuteScalarAsync<bool>(sql, new
        {
            Barcode = barcode,
            ExceptBookCopyId = exceptBookCopyId
        });
    }

    public async Task<bool> IsInUseAsync(int id)
    {
        using var connection = _dbHelper.GetConnection();

        const string sql = """
            SELECT CAST(CASE WHEN EXISTS (
                SELECT 1
                FROM LoanItems
                WHERE BookCopyId = @Id
            ) THEN 1 ELSE 0 END AS BIT)
            """;

        return await connection.ExecuteScalarAsync<bool>(sql, new { Id = id });
    }
}
