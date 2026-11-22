using BookNest.Data;
using BookNest.DTOs;
using BookNest.Extensions;
using BookNest.Services;
using Dapper;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using System.Globalization;

namespace BookNest.Controllers
{
    [ApiController]
    [Route("api/admin")]
    [Authorize(Roles = "admin")]
    public class AdminController(
        DatabaseConnection _context,
        StaffAccountService staffService,
        ActivityLogger activity) : ControllerBase
    {
        // ---------- Screen 16: System metrics ----------

        [HttpGet("metrics")]
        public async Task<IActionResult> Metrics()
        {
            using var db = _context.CreateConnection();

            var metrics = await db.QuerySingleAsync<AdminMetricsDTO>(
                @"SELECT
                    (SELECT COUNT(*) FROM Books WHERE IsArchived = 0)               AS TotalBooks,
                    (SELECT COUNT(*) FROM Users WHERE [Role] = 'member')            AS Members,
                    (SELECT COUNT(*) FROM Users WHERE [Role] IN ('staff', 'admin')) AS StaffAccounts,
                    (SELECT COUNT(*) FROM Loans WHERE ReturnedAt IS NULL)           AS ActiveLoans");

            // The last 6 months including this one, oldest first. Months with no loans show 0.
            var perMonth = await db.QueryAsync<LoansPerMonthDTO>(
                @"WITH Months AS (
                      SELECT DATEFROMPARTS(YEAR(SYSDATETIME()), MONTH(SYSDATETIME()), 1) AS MonthStart, 0 AS N
                      UNION ALL
                      SELECT DATEADD(MONTH, -1, MonthStart), N + 1 FROM Months WHERE N < 5
                  )
                  SELECT FORMAT(m.MonthStart, 'MMM', 'en-US') AS [Month],
                         (SELECT COUNT(*) FROM Loans l
                          WHERE l.BorrowedAt >= m.MonthStart
                            AND l.BorrowedAt <  DATEADD(MONTH, 1, m.MonthStart)) AS Loans
                  FROM Months m
                  ORDER BY m.MonthStart");

            // Every category is listed, even one with no books yet. Archived books are not counted.
            var perCategory = await db.QueryAsync<BooksByCategoryDTO>(
                @"SELECT c.Name AS Category, COUNT(b.BookId) AS Books
                  FROM Categories c
                  LEFT JOIN Books b ON b.CategoryId = c.CategoryId AND b.IsArchived = 0
                  GROUP BY c.CategoryId, c.Name
                  ORDER BY COUNT(b.BookId) DESC, c.Name");

            metrics.LoansPerMonth = perMonth.ToList();
            metrics.BooksByCategory = perCategory.ToList();
            metrics.RecentActivity = await LatestActivityAsync();
            return Ok(metrics);
        }

        // "Recent system activity" card: the 8 newest lines of the ActivityLog table.
        private async Task<List<ActivityItemDTO>> LatestActivityAsync()
        {
            try
            {
                using var db = _context.CreateConnection();
                var rows = await db.QueryAsync<ActivityLogRowDTO>(
                    @"SELECT TOP (8) ActorName AS Who, Description AS What, CreatedAt
                      FROM ActivityLog
                      ORDER BY CreatedAt DESC, ActivityId DESC");

                return rows.Select(r => new ActivityItemDTO
                {
                    Who = r.Who,
                    What = r.What,
                    Time = WhenText(r.CreatedAt),
                }).ToList();
            }
            catch (SqlException ex) when (ex.Number == 208)
            {
                // 208 = the table does not exist yet (005-activity-log.sql was not run).
                // The dashboard still works, the card just shows no activity.
                return new List<ActivityItemDTO>();
            }
        }

        // Today shows the clock time, yesterday shows "Yesterday", older shows the date.
        private static string WhenText(DateTime time)
        {
            var today = DateTime.Today;
            if (time.Date == today) return time.ToString("h:mm tt", CultureInfo.InvariantCulture);
            if (time.Date == today.AddDays(-1)) return "Yesterday";
            return time.ToDisplay();
        }

        // ---------- Screen 17: Manage Staff ----------

        // Staff and admins, active and removed. React shows IsActive as Active / Removed.
        [HttpGet("staff")]
        public async Task<IActionResult> StaffList(string? search)
        {
            search = string.IsNullOrWhiteSpace(search) ? null : search.Trim();

            using var db = _context.CreateConnection();
            var rows = await db.QueryAsync<StaffAccountRowDTO>(
                @"SELECT UserId AS Id, FullName, Email, Username, [Role], IsActive
                  FROM Users
                  WHERE [Role] IN ('staff', 'admin')
                    AND (@search IS NULL OR FullName LIKE N'%' + @search + N'%'
                                         OR Email    LIKE N'%' + @search + N'%'
                                         OR Username LIKE N'%' + @search + N'%')
                  ORDER BY FullName",
                new { search });
            return Ok(rows);
        }

        [HttpPost("staff")]
        public async Task<IActionResult> CreateStaff(CreateStaffRequestDTO dto)
        {
            var result = await staffService.CreateAsync(dto);
            if (result.Success)
                await activity.LogAsync(User.GetUserId(), $"Created staff account for {dto.FullName?.Trim()}");
            return result.ToActionResult();
        }

        [HttpPut("staff/{id:int}")]
        public async Task<IActionResult> UpdateStaff(int id, UpdateStaffRequestDTO dto)
        {
            var result = await staffService.UpdateAsync(User.GetUserId(), id, dto);
            if (result.Success)
                await activity.LogAsync(User.GetUserId(), $"Updated staff account of {dto.FullName?.Trim()}");
            return result.ToActionResult();
        }

        // The Remove / Restore buttons. "Remove" sets IsActive = 0 so history is kept.
        [HttpPut("staff/{id:int}/active")]
        public async Task<IActionResult> SetStaffActive(int id, SetStaffActiveRequestDTO dto)
        {
            var result = await staffService.SetActiveAsync(User.GetUserId(), id, dto.IsActive);
            if (result.Success)
            {
                using var db = _context.CreateConnection();
                var name = await db.ExecuteScalarAsync<string?>(
                    "SELECT FullName FROM Users WHERE UserId = @id", new { id });
                await activity.LogAsync(User.GetUserId(),
                    $"{(dto.IsActive ? "Restored" : "Removed")} staff account of {name}");
            }
            return result.ToActionResult();
        }

        // Set a new temporary password for a staff account (edit form).
        [HttpPut("staff/{id:int}/password")]
        public async Task<IActionResult> ResetStaffPassword(int id, ResetStaffPasswordRequestDTO dto)
        {
            var result = await staffService.ResetPasswordAsync(id, dto.NewPassword);
            if (result.Success)
            {
                using var db = _context.CreateConnection();
                var name = await db.ExecuteScalarAsync<string?>(
                    "SELECT FullName FROM Users WHERE UserId = @id", new { id });
                await activity.LogAsync(User.GetUserId(), $"Reset the password of {name}");
            }
            return result.ToActionResult();
        }

        // The Delete button on a removed staff account. Permanent, so it asks first in React.
        [HttpDelete("staff/{id:int}")]
        public async Task<IActionResult> DeleteStaff(int id)
        {
            using var db = _context.CreateConnection();
            var name = await db.ExecuteScalarAsync<string?>(
                "SELECT FullName FROM Users WHERE UserId = @id", new { id });

            var result = await staffService.DeleteAsync(User.GetUserId(), id);
            if (result.Success)
                await activity.LogAsync(User.GetUserId(), $"Deleted staff account of {name}");
            return result.ToActionResult();
        }

        // ---------- Screen 18: Manage Books (admin only part) ----------
        // The list, add and edit actions are the staff module's endpoints in StaffController
        // (GET /api/staff/books/all, POST /api/staff/books, PUT /api/staff/books/{id});
        // admins are allowed on every /api/staff endpoint. Only archive / restore lives here.

        [HttpPut("books/{id:int}/archive")]
        public async Task<IActionResult> Archive(int id, ArchiveBookRequestDTO dto)
        {
            using var db = _context.CreateConnection();
            var title = await db.ExecuteScalarAsync<string?>(
                "SELECT Title FROM Books WHERE BookId = @id", new { id });
            if (title is null) return NotFound(new { message = "Book not found." });

            await db.ExecuteAsync(
                "UPDATE Books SET IsArchived = @isArchived WHERE BookId = @id",
                new { id, isArchived = dto.IsArchived });

            await activity.LogAsync(User.GetUserId(),
                $"{(dto.IsArchived ? "Archived" : "Restored")} book \"{title}\"");

            return Ok(new
            {
                id,
                isArchived = dto.IsArchived,
                message = dto.IsArchived ? "Book archived. Its loan history is kept." : "Book restored to the catalog.",
            });
        }

        // ---------- Delete buttons (admin only) ----------
        // A delete is permanent, so it is only allowed for a book / member that is already
        // archived / deactivated AND has no loan or reservation history. History is never
        // erased: reports and fines depend on it. Otherwise the answer is a clear 409 message.

        [HttpDelete("books/{id:int}")]
        public async Task<IActionResult> DeleteBook(int id)
        {
            using var db = _context.CreateConnection();
            var title = await db.ExecuteScalarAsync<string?>(
                "SELECT Title FROM Books WHERE BookId = @id", new { id });
            if (title is null) return NotFound(new { message = "Book not found." });

            var isArchived = await db.ExecuteScalarAsync<bool>(
                "SELECT IsArchived FROM Books WHERE BookId = @id", new { id });
            if (!isArchived)
                return Conflict(new { message = "Archive the book first, then you can delete it." });

            var history = await db.ExecuteScalarAsync<int>(
                @"SELECT (SELECT COUNT(*) FROM Loans WHERE BookId = @id)
                       + (SELECT COUNT(*) FROM Reservations WHERE BookId = @id)",
                new { id });
            if (history > 0)
                return Conflict(new { message = "This book has loan or reservation history, so it cannot be deleted. Keep it archived instead." });

            try
            {
                await db.ExecuteAsync("DELETE FROM Books WHERE BookId = @id AND IsArchived = 1", new { id });
            }
            catch (SqlException ex) when (ex.Number == 547)
            {
                // a loan was created at the very same moment
                return Conflict(new { message = "This book has loan or reservation history, so it cannot be deleted. Keep it archived instead." });
            }

            await activity.LogAsync(User.GetUserId(), $"Deleted book \"{title}\"");
            return Ok(new { id, message = "Book deleted." });
        }

        [HttpDelete("members/{id:int}")]
        public async Task<IActionResult> DeleteMember(int id)
        {
            using var db = _context.CreateConnection();
            var member = await db.QuerySingleOrDefaultAsync<StaffAccountRowDTO>(
                @"SELECT UserId AS Id, FullName, Email, Username, [Role], IsActive
                  FROM Users WHERE UserId = @id AND [Role] = 'member'",
                new { id });
            if (member is null) return NotFound(new { message = "Member not found." });

            if (member.IsActive)
                return Conflict(new { message = "Deactivate the member first, then you can delete the account." });

            var history = await db.ExecuteScalarAsync<int>(
                @"SELECT (SELECT COUNT(*) FROM Loans WHERE UserId = @id)
                       + (SELECT COUNT(*) FROM Reservations WHERE UserId = @id)",
                new { id });
            if (history > 0)
                return Conflict(new { message = "This member has borrowing history, so the account cannot be deleted. Keep it deactivated instead." });

            try
            {
                await db.ExecuteAsync(
                    "DELETE FROM Users WHERE UserId = @id AND [Role] = 'member' AND IsActive = 0", new { id });
            }
            catch (SqlException ex) when (ex.Number == 547)
            {
                return Conflict(new { message = "This member has borrowing history, so the account cannot be deleted. Keep it deactivated instead." });
            }

            await activity.LogAsync(User.GetUserId(), $"Deleted member account of {member.FullName}");
            return Ok(new { id, message = "Member account deleted." });
        }
    }
}
