using BookNest.Data;
using BookNest.Models;
using BookNest.Repositories.Interfaces;
using Dapper;

namespace BookNest.Repositories
{
    public class FineRepository : IFineRepository
    {
        private readonly DatabaseConnection _db;

        public FineRepository(DatabaseConnection db)
        {
            _db = db;
        }

        public async Task<decimal> GetUnpaidTotalAsync(int userId)
        {
            var sql = @"
                SELECT COALESCE(SUM(f.Amount), 0)
                FROM Fine f
                JOIN Loan l ON l.LoanId = f.LoanId
                WHERE l.UserId = @UserId AND f.IsPaid = 0";

            using var connection = _db.CreateConnection();
            return await connection.ExecuteScalarAsync<decimal>(sql, new { UserId = userId });
        }

        public async Task<IEnumerable<Fine>> GetUnpaidByUserAsync(int userId)
        {
            var sql = @"
                SELECT f.FineId, f.LoanId, f.Amount, f.IsPaid, b.Title,
                       DATEDIFF(DAY, l.DueDate, l.ReturnedAt) AS DaysLate
                FROM Fine f
                JOIN Loan l ON l.LoanId = f.LoanId
                JOIN Book b ON b.BookId = l.BookId
                WHERE l.UserId = @UserId AND f.IsPaid = 0
                ORDER BY f.FineId";

            using var connection = _db.CreateConnection();
            return await connection.QueryAsync<Fine>(sql, new { UserId = userId });
        }

        public async Task<FinePayOutcome> MarkPaidAsync(int fineId)
        {
            using var connection = _db.CreateConnection();

            var changed = await connection.ExecuteAsync(
                "UPDATE Fine SET IsPaid = 1 WHERE FineId = @FineId AND IsPaid = 0",
                new { FineId = fineId });
            if (changed > 0) return FinePayOutcome.Paid;

            var exists = await connection.ExecuteScalarAsync<int>(
                "SELECT COUNT(1) FROM Fine WHERE FineId = @FineId", new { FineId = fineId });
            return exists == 0 ? FinePayOutcome.NotFound : FinePayOutcome.AlreadyPaid;
        }
    }
}
