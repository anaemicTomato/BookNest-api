using BookNest.Data;
using BookNest.Models;
using BookNest.Repositories.Interfaces;
using Dapper;
using Microsoft.Data.SqlClient;

namespace BookNest.Repositories
{
    public class UserRepository : IUserRepository
    {
        private readonly DatabaseConnection _db;

        public UserRepository(DatabaseConnection db)
        {
            _db = db;
        }

        public async Task<IEnumerable<User>> GetStaffAsync(string? search)
        {
            var sql = @"
                SELECT UserId, FullName, FirstName, MiddleName, LastName, Email, Username, IdNumber, [Role], IsActive, ApprovalStatus
                FROM [User]
                WHERE [Role] IN ('staff', 'admin')
                  AND (@Search IS NULL OR FullName LIKE N'%' + @Search + N'%'
                                       OR Email    LIKE N'%' + @Search + N'%'
                                       OR Username LIKE N'%' + @Search + N'%'
                                       OR IdNumber LIKE N'%' + @Search + N'%')
                ORDER BY FullName";

            using var connection = _db.CreateConnection();
            return await connection.QueryAsync<User>(sql, new { Search = search });
        }

        public async Task<IEnumerable<MemberOverview>> SearchMembersAsync(string? search)
        {
            var sql = @"
                SELECT u.UserId, u.FullName, u.FirstName, u.MiddleName, u.LastName, u.Email, u.Username, u.IdNumber, u.[Role], u.IsActive, u.ApprovalStatus,
                       (SELECT COUNT(*) FROM Loan l
                        WHERE l.UserId = u.UserId AND l.ReturnedAt IS NULL) AS BooksOut,
                       CAST(CASE WHEN EXISTS (SELECT 1 FROM Loan l
                                              WHERE l.UserId = u.UserId AND l.ReturnedAt IS NULL
                                                AND l.DueDate < CAST(SYSDATETIME() AS DATE))
                                 THEN 1 ELSE 0 END AS BIT) AS HasOverdue,
                       COALESCE((SELECT SUM(f.Amount) FROM Fine f
                                 JOIN Loan l ON l.LoanId = f.LoanId
                                 WHERE l.UserId = u.UserId AND f.IsPaid = 0), 0) AS UnpaidFines
                FROM [User] u
                WHERE u.[Role] = 'member'
                  AND u.ApprovalStatus = 'approved'
                  AND (@Search IS NULL
                       OR u.FullName LIKE N'%' + @Search + N'%'
                       OR u.Email    LIKE N'%' + @Search + N'%'
                       OR u.IdNumber LIKE N'%' + @Search + N'%'
                       OR CAST(u.UserId AS NVARCHAR(20)) = @Search)
                ORDER BY u.FullName";

            using var connection = _db.CreateConnection();
            return await connection.QueryAsync<MemberOverview>(sql, new { Search = search });
        }

        public async Task<bool> SetMemberActiveAsync(int id, bool isActive)
        {
            var sql = "UPDATE [User] SET IsActive = @IsActive WHERE UserId = @Id AND [Role] = 'member'";

            using var connection = _db.CreateConnection();
            return await connection.ExecuteAsync(sql, new { Id = id, IsActive = isActive }) > 0;
        }

        public async Task<User?> GetMemberByIdAsync(int id)
        {
            var sql = @"
                SELECT UserId, FullName, FirstName, MiddleName, LastName, Email, Username, IdNumber, [Role], IsActive, ApprovalStatus
                FROM [User]
                WHERE UserId = @Id AND [Role] = 'member'";

            using var connection = _db.CreateConnection();
            return await connection.QuerySingleOrDefaultAsync<User>(sql, new { Id = id });
        }

        public async Task<User?> GetActiveByUsernameAsync(string username)
        {
            var sql = @"
                SELECT UserId, FullName, FirstName, MiddleName, LastName, Email, Username, IdNumber, PasswordHash, [Role], IsActive, ApprovalStatus
                FROM [User]
                WHERE (Username = @Username OR IdNumber = @Username) AND IsActive = 1
                ORDER BY CASE WHEN Username = @Username THEN 0 ELSE 1 END";

            // Login accepts a username (admin) or an ID number (members and staff)
            using var connection = _db.CreateConnection();
            return await connection.QueryFirstOrDefaultAsync<User>(sql, new { Username = username });
        }

        public async Task<bool> UsernameOrEmailExistsAsync(string username, string email)
        {
            var sql = "SELECT COUNT(1) FROM [User] WHERE Username = @Username OR Email = @Email";

            using var connection = _db.CreateConnection();
            return await connection.ExecuteScalarAsync<int>(sql, new { Username = username, Email = email }) > 0;
        }

        public async Task<int?> CreateAsync(User user)
        {
            var sql = @"
                INSERT INTO [User] (FullName, FirstName, MiddleName, LastName, Email, Username, PasswordHash, [Role], ApprovalStatus)
                OUTPUT INSERTED.UserId
                VALUES (@FullName, @Email, @Username, @PasswordHash, @Role, @ApprovalStatus)";

            using var connection = _db.CreateConnection();
            try
            {
                return await connection.ExecuteScalarAsync<int>(sql, user);
            }
            catch (SqlException ex) when (ex.Number is 2627 or 2601)   // unique username or email
            {
                return null;
            }
        }

        public async Task<string?> GetFullNameAsync(int id)
        {
            var sql = "SELECT FullName FROM [User] WHERE UserId = @Id";

            using var connection = _db.CreateConnection();
            return await connection.ExecuteScalarAsync<string?>(sql, new { Id = id });
        }

        public async Task<bool> MemberHasHistoryAsync(int id)
        {
            var sql = @"
                SELECT (SELECT COUNT(*) FROM Loan WHERE UserId = @Id)
                     + (SELECT COUNT(*) FROM Reservation WHERE UserId = @Id)";

            using var connection = _db.CreateConnection();
            return await connection.ExecuteScalarAsync<int>(sql, new { Id = id }) > 0;
        }

        // True when the member still has a borrowed book that was not returned
        public async Task<bool> MemberHasOpenLoansAsync(int id)
        {
            var sql = "SELECT COUNT(*) FROM Loan WHERE UserId = @Id AND ReturnedAt IS NULL";

            using var connection = _db.CreateConnection();
            return await connection.ExecuteScalarAsync<int>(sql, new { Id = id }) > 0;
        }

        // Deletes a deactivated member together with their requests, fines, loan history and reservations.
        // All or nothing: if anything fails, nothing is deleted. The caller checks for open loans first.
        public async Task<bool> DeleteMemberAsync(int id)
        {
            using var connection = _db.CreateConnection();
            connection.Open();
            using var tx = connection.BeginTransaction();
            try
            {
                var p = new { Id = id };
                await connection.ExecuteAsync("DELETE FROM LoanRequest WHERE UserId = @Id", p, tx);
                await connection.ExecuteAsync("DELETE FROM Fine WHERE LoanId IN (SELECT LoanId FROM Loan WHERE UserId = @Id)", p, tx);
                await connection.ExecuteAsync("DELETE FROM Loan WHERE UserId = @Id", p, tx);
                await connection.ExecuteAsync("DELETE FROM Reservation WHERE UserId = @Id", p, tx);
                await connection.ExecuteAsync("DELETE FROM ActivityLog WHERE UserId = @Id", p, tx);
                var deleted = await connection.ExecuteAsync(
                    "DELETE FROM [User] WHERE UserId = @Id AND [Role] = 'member' AND IsActive = 0", p, tx);
                if (deleted == 0)
                {
                    tx.Rollback();
                    return false;
                }
                tx.Commit();
                return true;
            }
            catch (SqlException)
            {
                tx.Rollback();
                return false;
            }
        }
    }
}
