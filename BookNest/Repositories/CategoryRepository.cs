using BookNest.Data;
using BookNest.Models;
using BookNest.Repositories.Interfaces;
using Dapper;
using Microsoft.Data.SqlClient;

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
            var sql = @"
                SELECT c.CategoryId AS Id, c.Name,
                       (SELECT COUNT(*) FROM Book b WHERE b.CategoryId = c.CategoryId) AS BookCount
                FROM Category c
                ORDER BY c.Name";

            using var connection = _db.CreateConnection();
            return await connection.QueryAsync<Category>(sql);
        }

        public async Task<bool> ExistsAsync(int id)
        {
            var sql = "SELECT COUNT(1) FROM Category WHERE CategoryId = @Id";

            using var connection = _db.CreateConnection();
            return await connection.ExecuteScalarAsync<int>(sql, new { Id = id }) > 0;
        }

        public async Task<int?> CreateAsync(string name)
        {
            var sql = "INSERT INTO Category (Name) OUTPUT INSERTED.CategoryId VALUES (@Name)";

            using var connection = _db.CreateConnection();
            try
            {
                return await connection.ExecuteScalarAsync<int>(sql, new { Name = name });
            }
            catch (SqlException ex) when (ex.Number is 2627 or 2601)   // unique name
            {
                return null;
            }
        }

        public async Task<CategorySaveOutcome> RenameAsync(int id, string name)
        {
            var sql = "UPDATE Category SET Name = @Name WHERE CategoryId = @Id";

            using var connection = _db.CreateConnection();
            try
            {
                var changed = await connection.ExecuteAsync(sql, new { Id = id, Name = name });
                return changed == 0 ? CategorySaveOutcome.NotFound : CategorySaveOutcome.Saved;
            }
            catch (SqlException ex) when (ex.Number is 2627 or 2601)
            {
                return CategorySaveOutcome.DuplicateName;
            }
        }

        // Only an empty category can be deleted (archived books count as books too)
        public async Task<CategoryDeleteOutcome> DeleteEmptyAsync(int id)
        {
            var sql = @"
                DELETE FROM Category
                WHERE CategoryId = @Id
                  AND NOT EXISTS (SELECT 1 FROM Book WHERE CategoryId = @Id)";

            using var connection = _db.CreateConnection();
            try
            {
                if (await connection.ExecuteAsync(sql, new { Id = id }) > 0) return CategoryDeleteOutcome.Deleted;
            }
            catch (SqlException ex) when (ex.Number == 547)   // a book was added at the very same moment
            {
                return CategoryDeleteOutcome.HasBooks;
            }

            return await ExistsAsync(id) ? CategoryDeleteOutcome.HasBooks : CategoryDeleteOutcome.NotFound;
        }
    }
}
