using BookNest.Data;
using BookNest.Models;
using BookNest.Repositories.Interfaces;
using Dapper;
using Microsoft.Data.SqlClient;

namespace BookNest.Repositories
{
    public class BookRepository : IBookRepository
    {
        private readonly DatabaseConnection _db;

        public BookRepository(DatabaseConnection db)
        {
            _db = db;
        }

        public async Task<IEnumerable<Book>> SearchAsync(string? search, int? categoryId, bool includeArchived)
        {
            var sql = @"
                SELECT b.BookId AS Id, b.Title, b.Author, b.Isbn, b.CategoryId, c.Name AS Category,
                       b.TotalCopies, b.AvailableCopies, b.IsArchived
                FROM Book b
                JOIN Category c ON c.CategoryId = b.CategoryId
                WHERE (@IncludeArchived = 1 OR b.IsArchived = 0)
                  AND (@CategoryId IS NULL OR b.CategoryId = @CategoryId)
                  AND (@Search IS NULL OR b.Title  LIKE N'%' + @Search + N'%'
                                       OR b.Author LIKE N'%' + @Search + N'%'
                                       OR b.Isbn   LIKE N'%' + @Search + N'%')
                ORDER BY b.Title";

            using var connection = _db.CreateConnection();
            return await connection.QueryAsync<Book>(
                sql, new { Search = search, CategoryId = categoryId, IncludeArchived = includeArchived });
        }

        public async Task<BookDetails?> GetDetailsAsync(int id, int userId)
        {
            var sql = @"
                SELECT b.BookId AS Id, b.Title, b.Author, b.Isbn, b.CategoryId, c.Name AS Category,
                       b.TotalCopies, b.AvailableCopies, b.IsArchived,
                       CAST(CASE WHEN EXISTS (SELECT 1 FROM Loan l
                                              WHERE l.UserId = @UserId AND l.BookId = b.BookId AND l.ReturnedAt IS NULL)
                                 THEN 1 ELSE 0 END AS BIT) AS HasLoan,
                       CAST(CASE WHEN EXISTS (SELECT 1 FROM Reservation r
                                              WHERE r.UserId = @UserId AND r.BookId = b.BookId
                                                AND r.[Status] IN ('waiting', 'ready'))
                                 THEN 1 ELSE 0 END AS BIT) AS HasReservation,
                       CAST(CASE WHEN b.AvailableCopies > (SELECT COUNT(*) FROM Reservation r2
                                                           WHERE r2.BookId = b.BookId AND r2.[Status] = 'ready')
                                   OR EXISTS (SELECT 1 FROM Reservation r3
                                              WHERE r3.BookId = b.BookId AND r3.UserId = @UserId
                                                AND r3.[Status] = 'ready')
                                 THEN 1 ELSE 0 END AS BIT) AS CanBorrow,
                       CAST(CASE WHEN EXISTS (SELECT 1 FROM LoanRequest q
                                              WHERE q.UserId = @UserId AND q.BookId = b.BookId
                                                AND q.[Type] = 'borrow' AND q.[Status] = 'pending')
                                 THEN 1 ELSE 0 END AS BIT) AS HasPendingBorrow
                FROM Book b
                JOIN Category c ON c.CategoryId = b.CategoryId
                WHERE b.BookId = @Id AND b.IsArchived = 0";

            using var connection = _db.CreateConnection();
            return await connection.QuerySingleOrDefaultAsync<BookDetails>(
                sql, new { Id = id, UserId = userId });
        }

        public async Task<int?> CreateAsync(Book book)
        {
            var sql = @"
                INSERT INTO Book (Title, Author, Isbn, CategoryId, TotalCopies, AvailableCopies)
                OUTPUT INSERTED.BookId
                VALUES (@Title, @Author, @Isbn, @CategoryId, @TotalCopies, @AvailableCopies)";

            using var connection = _db.CreateConnection();
            try
            {
                return await connection.ExecuteScalarAsync<int>(sql, book);
            }
            catch (SqlException ex) when (ex.Number is 2627 or 2601)   // unique ISBN
            {
                return null;
            }
        }

        public async Task<BookSaveOutcome> UpdateAsync(Book book)
        {
            var sql = @"
                UPDATE Book
                SET Title = @Title, Author = @Author, Isbn = @Isbn, CategoryId = @CategoryId,
                    AvailableCopies = AvailableCopies + (@TotalCopies - TotalCopies),
                    TotalCopies = @TotalCopies
                WHERE BookId = @Id";

            using var connection = _db.CreateConnection();
            try
            {
                var changed = await connection.ExecuteAsync(sql, book);
                return changed == 0 ? BookSaveOutcome.NotFound : BookSaveOutcome.Saved;
            }
            catch (SqlException ex) when (ex.Number is 2627 or 2601)
            {
                return BookSaveOutcome.DuplicateIsbn;
            }
            catch (SqlException ex) when (ex.Number == 547)            // CHECK: fewer copies than on loan
            {
                return BookSaveOutcome.CopiesBelowLoaned;
            }
        }

        public async Task<IEnumerable<Book>> GetNewArrivalsAsync(int count)
        {
            var sql = @"
                SELECT TOP (@Count) b.BookId AS Id, b.Title, b.Author, b.Isbn, b.CategoryId, c.Name AS Category,
                       b.TotalCopies, b.AvailableCopies, b.IsArchived
                FROM Book b
                JOIN Category c ON c.CategoryId = b.CategoryId
                WHERE b.IsArchived = 0
                ORDER BY b.BookId DESC";

            using var connection = _db.CreateConnection();
            return await connection.QueryAsync<Book>(sql, new { Count = count });
        }

        public async Task<Book?> GetByIdAsync(int id)
        {
            var sql = @"
                SELECT b.BookId AS Id, b.Title, b.Author, b.Isbn, b.CategoryId, c.Name AS Category,
                       b.TotalCopies, b.AvailableCopies, b.IsArchived
                FROM Book b
                JOIN Category c ON c.CategoryId = b.CategoryId
                WHERE b.BookId = @Id";

            using var connection = _db.CreateConnection();
            return await connection.QuerySingleOrDefaultAsync<Book>(sql, new { Id = id });
        }

        public async Task SetArchivedAsync(int id, bool isArchived)
        {
            var sql = "UPDATE Book SET IsArchived = @IsArchived WHERE BookId = @Id";

            using var connection = _db.CreateConnection();
            await connection.ExecuteAsync(sql, new { Id = id, IsArchived = isArchived });
        }

        public async Task<bool> HasHistoryAsync(int id)
        {
            var sql = @"
                SELECT (SELECT COUNT(*) FROM Loan WHERE BookId = @Id)
                     + (SELECT COUNT(*) FROM Reservation WHERE BookId = @Id)";

            using var connection = _db.CreateConnection();
            return await connection.ExecuteScalarAsync<int>(sql, new { Id = id }) > 0;
        }

        public async Task<bool> DeleteArchivedAsync(int id)
        {
            var sql = "DELETE FROM Book WHERE BookId = @Id AND IsArchived = 1";

            using var connection = _db.CreateConnection();
            try
            {
                await connection.ExecuteAsync(sql, new { Id = id });
                return true;
            }
            catch (SqlException ex) when (ex.Number == 547)   // a loan was created at the very same moment
            {
                return false;
            }
        }
    }
}
