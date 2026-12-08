using Dapper;
using SLib23T1080033.DataLayer.Interfaces;
using SLib23T1080033.Models.Constant;
using SLib23T1080033.Models.DTOs;
using SLib23T1080033.Models.Entities;

namespace SLib23T1080033.DataLayer.SQLServer;

public class BookRepository : IBookRepository
{
    private readonly DbHelper _dbHelper;

    public BookRepository(DbHelper dbHelper)
    {
        _dbHelper = dbHelper;
    }

    public async Task<BookPageDTO> GetPageAsync(
        int? categoryId,
        int? publisherId,
        int? languageId,
        string? keyword,
        bool includeInactive,
        int page,
        int pageSize)
    {
        using var connection = _dbHelper.GetConnection();

        const string sql = """
            SELECT COUNT(*)
            FROM Books b
            WHERE (@IncludeInactive = 1 OR b.IsActive = 1)
              AND (@PublisherId IS NULL OR b.PublisherId = @PublisherId)
              AND (@LanguageId IS NULL OR b.LanguageId = @LanguageId)
              AND (@CategoryId IS NULL OR EXISTS (
                    SELECT 1
                    FROM BookCategories bc
                    WHERE bc.BookId = b.BookId
                      AND bc.CategoryId = @CategoryId
              ))
              AND (@Keyword IS NULL OR (
                    b.Title LIKE '%' + @Keyword + '%'
                 OR b.Subtitle LIKE '%' + @Keyword + '%'
                 OR b.ISBN LIKE '%' + @Keyword + '%'
                 OR EXISTS (
                        SELECT 1
                        FROM BookAuthors ba
                        INNER JOIN Authors a ON a.AuthorId = ba.AuthorId
                        WHERE ba.BookId = b.BookId
                          AND a.AuthorName LIKE '%' + @Keyword + '%'
                 )
              ));

            SELECT
                b.*,
                p.PublisherName,
                l.LanguageName,
                ISNULL(STUFF((
                    SELECT ', ' + a.AuthorName
                    FROM BookAuthors ba
                    INNER JOIN Authors a ON a.AuthorId = ba.AuthorId
                    WHERE ba.BookId = b.BookId
                    ORDER BY ba.AuthorOrder, a.AuthorName
                    FOR XML PATH(''), TYPE
                ).value('.', 'NVARCHAR(MAX)'), 1, 2, ''), N'') AS AuthorsText,
                ISNULL(STUFF((
                    SELECT ', ' + c.CategoryName
                    FROM BookCategories bc
                    INNER JOIN Categories c ON c.CategoryId = bc.CategoryId
                    WHERE bc.BookId = b.BookId
                    ORDER BY c.CategoryName
                    FOR XML PATH(''), TYPE
                ).value('.', 'NVARCHAR(MAX)'), 1, 2, ''), N'') AS CategoriesText,
                (SELECT COUNT(*) FROM BookCopies cp WHERE cp.BookId = b.BookId) AS TotalCopies,
                (SELECT COUNT(*) FROM BookCopies cp WHERE cp.BookId = b.BookId AND cp.CopyStatus = @AvailableStatus) AS AvailableCopies
            FROM Books b
            LEFT JOIN Publishers p ON p.PublisherId = b.PublisherId
            LEFT JOIN Languages l ON l.LanguageId = b.LanguageId
            WHERE (@IncludeInactive = 1 OR b.IsActive = 1)
              AND (@PublisherId IS NULL OR b.PublisherId = @PublisherId)
              AND (@LanguageId IS NULL OR b.LanguageId = @LanguageId)
              AND (@CategoryId IS NULL OR EXISTS (
                    SELECT 1
                    FROM BookCategories bc
                    WHERE bc.BookId = b.BookId
                      AND bc.CategoryId = @CategoryId
              ))
              AND (@Keyword IS NULL OR (
                    b.Title LIKE '%' + @Keyword + '%'
                 OR b.Subtitle LIKE '%' + @Keyword + '%'
                 OR b.ISBN LIKE '%' + @Keyword + '%'
                 OR EXISTS (
                        SELECT 1
                        FROM BookAuthors ba
                        INNER JOIN Authors a ON a.AuthorId = ba.AuthorId
                        WHERE ba.BookId = b.BookId
                          AND a.AuthorName LIKE '%' + @Keyword + '%'
                 )
              ))
            ORDER BY b.BookId DESC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """;

        using var results = await connection.QueryMultipleAsync(sql, new
        {
            CategoryId = categoryId,
            PublisherId = publisherId,
            LanguageId = languageId,
            Keyword = keyword,
            IncludeInactive = includeInactive ? 1 : 0,
            AvailableStatus = DatabaseConstant.BOOKCOPIES_COPYSTATUS_AVAILABLE,
            Offset = (long)(page - 1) * pageSize,
            PageSize = pageSize
        });

        var totalCount = await results.ReadSingleAsync<int>();
        var items = (await results.ReadAsync<BookDTO>()).AsList();

        return new BookPageDTO
        {
            Items = items,
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount
        };
    }

    public async Task<BookDTO?> GetAsync(int id)
    {
        using var connection = _dbHelper.GetConnection();

        const string sql = """
            SELECT
                b.*,
                p.PublisherName,
                l.LanguageName,
                ISNULL(STUFF((
                    SELECT ', ' + a.AuthorName
                    FROM BookAuthors ba
                    INNER JOIN Authors a ON a.AuthorId = ba.AuthorId
                    WHERE ba.BookId = b.BookId
                    ORDER BY ba.AuthorOrder, a.AuthorName
                    FOR XML PATH(''), TYPE
                ).value('.', 'NVARCHAR(MAX)'), 1, 2, ''), N'') AS AuthorsText,
                ISNULL(STUFF((
                    SELECT ', ' + c.CategoryName
                    FROM BookCategories bc
                    INNER JOIN Categories c ON c.CategoryId = bc.CategoryId
                    WHERE bc.BookId = b.BookId
                    ORDER BY c.CategoryName
                    FOR XML PATH(''), TYPE
                ).value('.', 'NVARCHAR(MAX)'), 1, 2, ''), N'') AS CategoriesText,
                (SELECT COUNT(*) FROM BookCopies cp WHERE cp.BookId = b.BookId) AS TotalCopies,
                (SELECT COUNT(*) FROM BookCopies cp WHERE cp.BookId = b.BookId AND cp.CopyStatus = @AvailableStatus) AS AvailableCopies
            FROM Books b
            LEFT JOIN Publishers p ON p.PublisherId = b.PublisherId
            LEFT JOIN Languages l ON l.LanguageId = b.LanguageId
            WHERE b.BookId = @Id
            """;

        return await connection.QueryFirstOrDefaultAsync<BookDTO>(sql, new
        {
            Id = id,
            AvailableStatus = DatabaseConstant.BOOKCOPIES_COPYSTATUS_AVAILABLE
        });
    }

    public async Task<IReadOnlyList<int>> GetAssignedAuthorIdsAsync(int bookId)
    {
        using var connection = _dbHelper.GetConnection();

        const string sql = """
            SELECT AuthorId
            FROM BookAuthors
            WHERE BookId = @BookId
            ORDER BY AuthorOrder, AuthorId
            """;

        return (await connection.QueryAsync<int>(sql, new { BookId = bookId })).AsList();
    }

    public async Task<IReadOnlyList<int>> GetAssignedCategoryIdsAsync(int bookId)
    {
        using var connection = _dbHelper.GetConnection();

        const string sql = """
            SELECT CategoryId
            FROM BookCategories
            WHERE BookId = @BookId
            ORDER BY CategoryId
            """;

        return (await connection.QueryAsync<int>(sql, new { BookId = bookId })).AsList();
    }

    public async Task<int> AddAsync(Book book)
    {
        using var connection = _dbHelper.GetConnection();

        const string sql = """
            INSERT INTO Books
                (ISBN, Title, Subtitle, PublisherId, LanguageId, PublicationYear,
                 Edition, Description, PageCount, CoverImagePath, IsActive, CreatedAt, UpdatedAt)
            OUTPUT INSERTED.BookId
            VALUES
                (@ISBN, @Title, @Subtitle, @PublisherId, @LanguageId, @PublicationYear,
                 @Edition, @Description, @PageCount, @CoverImagePath, @IsActive, @CreatedAt, @UpdatedAt)
            """;

        return await connection.ExecuteScalarAsync<int>(sql, book);
    }

    public async Task<bool> UpdateAsync(Book book, IReadOnlyList<int> authorIds, IReadOnlyList<int> categoryIds)
    {
        using var connection = _dbHelper.GetConnection();
        await connection.OpenAsync();
        using var transaction = connection.BeginTransaction();

        try
        {
            const string updateBookSql = """
                UPDATE Books
                SET ISBN = @ISBN,
                    Title = @Title,
                    Subtitle = @Subtitle,
                    PublisherId = @PublisherId,
                    LanguageId = @LanguageId,
                    PublicationYear = @PublicationYear,
                    Edition = @Edition,
                    Description = @Description,
                    PageCount = @PageCount,
                    CoverImagePath = @CoverImagePath,
                    UpdatedAt = @UpdatedAt
                WHERE BookId = @BookId
                """;

            var affected = await connection.ExecuteAsync(updateBookSql, book, transaction);
            if (affected == 0)
            {
                transaction.Rollback();
                return false;
            }

            await connection.ExecuteAsync(
                "DELETE FROM BookAuthors WHERE BookId = @BookId",
                new { book.BookId },
                transaction);

            if (authorIds.Count > 0)
            {
                const string insertAuthorSql = """
                    INSERT INTO BookAuthors (BookId, AuthorId, AuthorOrder, Contribution)
                    VALUES (@BookId, @AuthorId, @AuthorOrder, NULL)
                    """;

                for (short i = 0; i < authorIds.Count; i++)
                {
                    await connection.ExecuteAsync(insertAuthorSql, new
                    {
                        book.BookId,
                        AuthorId = authorIds[i],
                        AuthorOrder = (short)(i + 1)
                    }, transaction);
                }
            }

            await connection.ExecuteAsync(
                "DELETE FROM BookCategories WHERE BookId = @BookId",
                new { book.BookId },
                transaction);

            if (categoryIds.Count > 0)
            {
                const string insertCategorySql = """
                    INSERT INTO BookCategories (BookId, CategoryId)
                    VALUES (@BookId, @CategoryId)
                    """;

                foreach (var categoryId in categoryIds)
                {
                    await connection.ExecuteAsync(insertCategorySql, new
                    {
                        book.BookId,
                        CategoryId = categoryId
                    }, transaction);
                }
            }

            transaction.Commit();
            return true;
        }
        catch
        {
            transaction.Rollback();
            throw;
        }
    }

    public async Task<int> SetActiveAsync(int id, bool isActive)
    {
        using var connection = _dbHelper.GetConnection();

        const string sql = """
            UPDATE Books
            SET IsActive = @IsActive,
                UpdatedAt = @UpdatedAt
            WHERE BookId = @Id
            """;

        return await connection.ExecuteAsync(sql, new
        {
            Id = id,
            IsActive = isActive,
            UpdatedAt = DateTime.Now
        });
    }

    public async Task<bool> IsbnExistsAsync(string isbn, int? exceptBookId = null)
    {
        using var connection = _dbHelper.GetConnection();

        const string sql = """
            SELECT CAST(CASE WHEN EXISTS (
                SELECT 1
                FROM Books
                WHERE ISBN = @Isbn
                  AND (@ExceptBookId IS NULL OR BookId <> @ExceptBookId)
            ) THEN 1 ELSE 0 END AS BIT)
            """;

        return await connection.ExecuteScalarAsync<bool>(sql, new
        {
            Isbn = isbn,
            ExceptBookId = exceptBookId
        });
    }

    public async Task<Author> QuickAddAuthorAsync(string authorName)
    {
        using var connection = _dbHelper.GetConnection();

        const string findSql = """
            SELECT TOP 1 *
            FROM Authors
            WHERE LOWER(LTRIM(RTRIM(AuthorName))) = LOWER(@AuthorName)
            """;

        var existing = await connection.QueryFirstOrDefaultAsync<Author>(
            findSql, new { AuthorName = authorName });

        if (existing is not null)
            return existing;

        const string insertSql = """
            INSERT INTO Authors (AuthorName, Biography, BirthDate, DeathDate, IsActive)
            OUTPUT INSERTED.*
            VALUES (@AuthorName, NULL, NULL, NULL, 1)
            """;

        return await connection.QuerySingleAsync<Author>(
            insertSql, new { AuthorName = authorName });
    }
}
