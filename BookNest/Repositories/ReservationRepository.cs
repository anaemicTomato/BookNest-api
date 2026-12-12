using BookNest.Data;
using BookNest.Models;
using BookNest.Repositories.Interfaces;
using Dapper;

namespace BookNest.Repositories
{
    public class ReservationRepository : IReservationRepository
    {
        private readonly DatabaseConnection _db;

        public ReservationRepository(DatabaseConnection db)
        {
            _db = db;
        }

        public async Task<IEnumerable<Reservation>> GetOpenByUserAsync(int userId)
        {
            var sql = @"
                SELECT r.ReservationId, r.UserId, r.BookId, r.ReservedAt, r.[Status], b.Title,
                       (SELECT COUNT(*) FROM Reservation r2
                        WHERE r2.BookId = r.BookId AND r2.[Status] = 'waiting'
                          AND r2.ReservedAt <= r.ReservedAt) AS PlaceInLine
                FROM Reservation r
                JOIN Book b ON b.BookId = r.BookId
                WHERE r.UserId = @UserId AND r.[Status] IN ('waiting', 'ready')
                ORDER BY r.ReservedAt";

            using var connection = _db.CreateConnection();
            return await connection.QueryAsync<Reservation>(sql, new { UserId = userId });
        }
    }
}
