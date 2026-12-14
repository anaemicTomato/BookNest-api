using BookNest.Data;
using BookNest.Models;
using BookNest.Repositories.Interfaces;
using Dapper;

namespace BookNest.Repositories
{
    public class LoanRepository : ILoanRepository
    {
        private readonly DatabaseConnection _db;

        public LoanRepository(DatabaseConnection db)
        {
            _db = db;
        }

        public async Task<IEnumerable<Loan>> GetCurrentByUserAsync(int userId)
        {
            var sql = @"
                SELECT l.LoanId, l.UserId, l.BookId, b.Title, b.Author, l.BorrowedAt, l.DueDate,
                       DATEDIFF(DAY, CAST(SYSDATETIME() AS DATE), l.DueDate) AS DaysLeft,
                       CAST(CASE WHEN EXISTS (SELECT 1 FROM LoanRequest q
                                              WHERE q.LoanId = l.LoanId AND q.[Type] = 'return' AND q.[Status] = 'pending')
                                 THEN 1 ELSE 0 END AS BIT) AS ReturnRequested
                FROM Loan l
                JOIN Book b ON b.BookId = l.BookId
                WHERE l.UserId = @UserId AND l.ReturnedAt IS NULL
                ORDER BY l.DueDate";

            using var connection = _db.CreateConnection();
            return await connection.QueryAsync<Loan>(sql, new { UserId = userId });
        }

        public async Task<IEnumerable<Loan>> GetHistoryByUserAsync(int userId)
        {
            var sql = @"
                SELECT l.LoanId, l.UserId, l.BookId, b.Title, b.Author, l.BorrowedAt, l.ReturnedAt,
                       CAST(CASE WHEN l.ReturnedAt > l.DueDate THEN 1 ELSE 0 END AS BIT) AS WasLate
                FROM Loan l
                JOIN Book b ON b.BookId = l.BookId
                WHERE l.UserId = @UserId AND l.ReturnedAt IS NOT NULL
                ORDER BY l.ReturnedAt DESC, l.LoanId DESC";

            using var connection = _db.CreateConnection();
            return await connection.QueryAsync<Loan>(sql, new { UserId = userId });
        }

        public async Task<IEnumerable<Loan>> SearchOpenAsync(string? search)
        {
            var sql = @"
                SELECT l.LoanId, l.UserId, l.BookId, b.Title, b.Author, u.FullName AS MemberName,
                       l.BorrowedAt, l.DueDate,
                       CASE WHEN l.DueDate < CAST(SYSDATETIME() AS DATE)
                            THEN DATEDIFF(DAY, l.DueDate, CAST(SYSDATETIME() AS DATE))
                            ELSE 0 END AS DaysLate
                FROM Loan l
                JOIN Book b ON b.BookId = l.BookId
                JOIN [User] u ON u.UserId = l.UserId
                WHERE l.ReturnedAt IS NULL
                  AND (@Search IS NULL
                       OR b.Title    LIKE N'%' + @Search + N'%'
                       OR b.Isbn     LIKE N'%' + @Search + N'%'
                       OR u.FullName LIKE N'%' + @Search + N'%')
                ORDER BY l.DueDate";

            using var connection = _db.CreateConnection();
            return await connection.QueryAsync<Loan>(sql, new { Search = search });
        }

        public async Task<Loan?> GetByIdAsync(int loanId)
        {
            var sql = @"
                SELECT l.LoanId, l.UserId, l.BookId, l.BorrowedAt, l.DueDate, l.ReturnedAt,
                       b.Title, b.Author, u.FullName AS MemberName
                FROM Loan l
                JOIN Book b ON b.BookId = l.BookId
                JOIN [User] u ON u.UserId = l.UserId
                WHERE l.LoanId = @LoanId";

            using var connection = _db.CreateConnection();
            return await connection.QuerySingleOrDefaultAsync<Loan>(sql, new { LoanId = loanId });
        }

        public async Task<IEnumerable<Loan>> GetActiveAsync(DateTime? from, DateTime? to)
        {
            var sql = @"
                SELECT l.LoanId, u.FullName AS MemberName, b.Title, l.DueDate
                FROM Loan l
                JOIN [User] u ON u.UserId = l.UserId
                JOIN Book b ON b.BookId = l.BookId
                WHERE l.ReturnedAt IS NULL
                  AND (@From IS NULL OR l.BorrowedAt >= @From)
                  AND (@To   IS NULL OR l.BorrowedAt <= @To)
                ORDER BY l.DueDate";

            using var connection = _db.CreateConnection();
            return await connection.QueryAsync<Loan>(sql, new { From = from, To = to });
        }

        public async Task<IEnumerable<Loan>> GetOverdueAsync()
        {
            var sql = @"
                SELECT l.LoanId, u.FullName AS MemberName, b.Title,
                       DATEDIFF(DAY, l.DueDate, CAST(SYSDATETIME() AS DATE)) AS DaysLate
                FROM Loan l
                JOIN [User] u ON u.UserId = l.UserId
                JOIN Book b ON b.BookId = l.BookId
                WHERE l.ReturnedAt IS NULL AND l.DueDate < CAST(SYSDATETIME() AS DATE)
                ORDER BY DaysLate DESC";

            using var connection = _db.CreateConnection();
            return await connection.QueryAsync<Loan>(sql);
        }

        public async Task<IEnumerable<PopularBook>> GetPopularAsync(DateTime? from, DateTime? to)
        {
            var sql = @"
                SELECT TOP (5) b.BookId AS Id, b.Title, COUNT(*) AS TimesBorrowed
                FROM Loan l
                JOIN Book b ON b.BookId = l.BookId
                WHERE (@From IS NULL OR l.BorrowedAt >= @From)
                  AND (@To   IS NULL OR l.BorrowedAt <= @To)
                GROUP BY b.BookId, b.Title
                ORDER BY COUNT(*) DESC";

            using var connection = _db.CreateConnection();
            return await connection.QueryAsync<PopularBook>(sql, new { From = from, To = to });
        }
    }
}
