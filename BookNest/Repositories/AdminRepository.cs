using BookNest.Data;
using BookNest.Models;
using BookNest.Repositories.Interfaces;
using Dapper;
using Microsoft.Data.SqlClient;

namespace BookNest.Repositories
{
    public class AdminRepository : IAdminRepository
    {
        private readonly DatabaseConnection _db;

        public AdminRepository(DatabaseConnection db)
        {
            _db = db;
        }

        public async Task<AdminMetrics> GetMetricsAsync()
        {
            var sql = @"
                SELECT
                    (SELECT COUNT(*) FROM Book WHERE IsArchived = 0)               AS TotalBooks,
                    (SELECT COUNT(*) FROM [User] WHERE [Role] = 'member')            AS Members,
                    (SELECT COUNT(*) FROM [User] WHERE [Role] IN ('staff', 'admin')) AS StaffAccounts,
                    (SELECT COUNT(*) FROM Loan WHERE ReturnedAt IS NULL)           AS ActiveLoans";

            using var connection = _db.CreateConnection();
            return await connection.QuerySingleAsync<AdminMetrics>(sql);
        }

        public async Task<IEnumerable<LoansPerMonth>> GetLoansPerMonthAsync()
        {
            var sql = @"
                WITH Months AS (
                    SELECT DATEFROMPARTS(YEAR(SYSDATETIME()), MONTH(SYSDATETIME()), 1) AS MonthStart, 0 AS N
                    UNION ALL
                    SELECT DATEADD(MONTH, -1, MonthStart), N + 1 FROM Months WHERE N < 5
                )
                SELECT FORMAT(m.MonthStart, 'MMM', 'en-US') AS [Month],
                       (SELECT COUNT(*) FROM Loan l
                        WHERE l.BorrowedAt >= m.MonthStart
                          AND l.BorrowedAt <  DATEADD(MONTH, 1, m.MonthStart)) AS Loans
                FROM Months m
                ORDER BY m.MonthStart";

            using var connection = _db.CreateConnection();
            return await connection.QueryAsync<LoansPerMonth>(sql);
        }

        public async Task<IEnumerable<BooksByCategory>> GetBooksByCategoryAsync()
        {
            var sql = @"
                SELECT c.Name AS Category, COUNT(b.BookId) AS Books
                FROM Category c
                LEFT JOIN Book b ON b.CategoryId = c.CategoryId AND b.IsArchived = 0
                GROUP BY c.CategoryId, c.Name
                ORDER BY COUNT(b.BookId) DESC, c.Name";

            using var connection = _db.CreateConnection();
            return await connection.QueryAsync<BooksByCategory>(sql);
        }

        public async Task<IEnumerable<ActivityLog>> GetLatestActivityAsync(int count)
        {
            var sql = @"
                SELECT TOP (@Count) ActorName AS Who, Description AS What, CreatedAt
                FROM ActivityLog
                ORDER BY CreatedAt DESC, ActivityId DESC";

            try
            {
                using var connection = _db.CreateConnection();
                return await connection.QueryAsync<ActivityLog>(sql, new { Count = count });
            }
            catch (SqlException ex) when (ex.Number == 208)
            {
                // 208 = the table does not exist yet (005-activity-log.sql was not run).
                // The dashboard still works, the card just shows no activity.
                return Enumerable.Empty<ActivityLog>();
            }
        }
    }
}
