using BookNest.Data;
using BookNest.Models;
using BookNest.Repositories.Interfaces;
using Dapper;

namespace BookNest.Repositories
{
    public class StaffRepository : IStaffRepository
    {
        private readonly DatabaseConnection _db;

        public StaffRepository(DatabaseConnection db)
        {
            _db = db;
        }

        public async Task<StaffCounts> GetDashboardCountsAsync()
        {
            var sql = @"
                SELECT
                    (SELECT COUNT(*) FROM Loan WHERE ReturnedAt IS NULL) AS ActiveLoans,
                    (SELECT COUNT(*) FROM Loan WHERE ReturnedAt IS NULL
                        AND DueDate = CAST(SYSDATETIME() AS DATE)) AS DueToday,
                    (SELECT COUNT(*) FROM Loan WHERE ReturnedAt IS NULL
                        AND DueDate < CAST(SYSDATETIME() AS DATE)) AS Overdue,
                    (SELECT COUNT(*) FROM Reservation WHERE [Status] = 'ready') AS ReservationsReady";

            using var connection = _db.CreateConnection();
            return await connection.QuerySingleAsync<StaffCounts>(sql);
        }

        public async Task<IEnumerable<RecentActivity>> GetRecentActivityAsync(int count)
        {
            var sql = @"
                SELECT TOP (@Count) Member, Book, Action, OccurredAt FROM (
                    SELECT u.FullName AS Member, b.Title AS Book, 'Borrowed' AS Action,
                           l.BorrowedAt AS OccurredAt, l.LoanId AS SortId
                    FROM Loan l
                    JOIN [User] u ON u.UserId = l.UserId
                    JOIN Book b ON b.BookId = l.BookId
                    UNION ALL
                    SELECT u.FullName, b.Title,
                           CASE WHEN l.ReturnedAt > l.DueDate THEN 'Returned late' ELSE 'Returned' END,
                           l.ReturnedAt, l.LoanId
                    FROM Loan l
                    JOIN [User] u ON u.UserId = l.UserId
                    JOIN Book b ON b.BookId = l.BookId
                    WHERE l.ReturnedAt IS NOT NULL
                    UNION ALL
                    SELECT u.FullName, b.Title, 'Reserved',
                           CAST(r.ReservedAt AS DATE), r.ReservationId
                    FROM Reservation r
                    JOIN [User] u ON u.UserId = r.UserId
                    JOIN Book b ON b.BookId = r.BookId
                ) a
                ORDER BY OccurredAt DESC, SortId DESC";

            using var connection = _db.CreateConnection();
            return await connection.QueryAsync<RecentActivity>(sql, new { Count = count });
        }
    }
}
