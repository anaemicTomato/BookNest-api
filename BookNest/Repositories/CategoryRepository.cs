using BookNest.Data;
using BookNest.Models;
using BookNest.Repositories.Interfaces;
using Dapper;

namespace BookNest.Repositories
{
    public class CategoryRepository : ICategoryRepository
    {
        private readonly DatabaseConnection _db;

        public CategoryRepository(DatabaseConnection db)
        {
            _db = db;
        }

        public async Task<IEnumerable<Category>> GetAllAsync()
        {
            var sql = "SELECT CategoryId AS Id, Name FROM Category ORDER BY Name";

            using var connection = _db.CreateConnection();
            return await connection.QueryAsync<Category>(sql);
        }

        public async Task<bool> ExistsAsync(int id)
        {
            var sql = "SELECT COUNT(1) FROM Category WHERE CategoryId = @Id";

            using var connection = _db.CreateConnection();
            return await connection.ExecuteScalarAsync<int>(sql, new { Id = id }) > 0;
        }
    }
}
