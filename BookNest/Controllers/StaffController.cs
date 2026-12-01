using BookNest.Data;
using BookNest.DTOs;
using BookNest.DTOs.StaffDTOs;
using BookNest.Extensions;
using BookNest.Services;
using BookNest.Settings;
using Dapper;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Options;


namespace BookNest.Controllers
{
    [ApiController]
    [Route("api/staff")]
    [Authorize(Roles = "staff,admin")]
    public class StaffController(
        DatabaseConnection _context,
        LoanService loanService,
        RegistrationService registrations,
        MemberAccountService memberAccounts,
        IOptions<LoanSettings> loanOptions,
        ActivityLogger activity) : ControllerBase
    {
        private static string? Clean(string? s) =>
            string.IsNullOrWhiteSpace(s) ? null : s.Trim();

        // ───────────── DASHBOARD (screen 10) ─────────────

        [HttpGet("dashboard")]
        public async Task<IActionResult> Dashboard()
        {
            using var db = _context.CreateConnection();

            var counts = await db.QuerySingleAsync<StaffDashboardDTO>(
                @"SELECT
                    (SELECT COUNT(*) FROM Loans WHERE ReturnedAt IS NULL) AS ActiveLoans,
                    (SELECT COUNT(*) FROM Loans WHERE ReturnedAt IS NULL
                        AND DueDate = CAST(SYSDATETIME() AS DATE)) AS DueToday, 
                    (SELECT COUNT(*) FROM Loans WHERE ReturnedAt IS NULL
                        AND DueDate < CAST(SYSDATETIME() AS DATE)) AS Overdue,
                    (SELECT COUNT(*) FROM Reservations WHERE [Status] = 'ready') AS ReservationsReady");

            // Loans only store a DATE, so recent activity has a date but no clock time
            var recent = await db.QueryAsync<ActivityRowDTO>(
                @"SELECT TOP (10) Member, Book, Action, OccurredAt FROM (
                    SELECT u.FullName AS Member, b.Title AS Book, 'Borrowed' AS Action,
                           l.BorrowedAt AS OccurredAt, l.LoanId AS SortId
                    FROM Loans l
                    JOIN Users u ON u.UserId = l.UserId
                    JOIN Books b ON b.BookId = l.BookId
                    UNION ALL
                    SELECT u.FullName, b.Title,
                           CASE WHEN l.ReturnedAt > l.DueDate THEN 'Returned late' ELSE 'Returned' END,
                           l.ReturnedAt, l.LoanId
                    FROM Loans l
                    JOIN Users u ON u.UserId = l.UserId
                    JOIN Books b ON b.BookId = l.BookId
                    WHERE l.ReturnedAt IS NOT NULL
                    UNION ALL
                    SELECT u.FullName, b.Title, 'Reserved',
                           CAST(r.ReservedAt AS DATE), r.ReservationId
                    FROM Reservations r
                    JOIN Users u ON u.UserId = r.UserId
                    JOIN Books b ON b.BookId = r.BookId
                  ) a
                  ORDER BY OccurredAt DESC, SortId DESC");

            return Ok(new
            {
                counts.ActiveLoans,
                counts.DueToday,
                counts.Overdue,
                counts.ReservationsReady,
                recentActivity = recent.Select(a => new
                {
                    a.Member,
                    a.Book,
                    a.Action,
                    date = a.OccurredAt.ToDisplay(),
                }),
            });
        }

        // ───────────── MEMBERS (screens 11 and 14) ─────────────

        [HttpGet("members")]
        public async Task<IActionResult> Members(string? search)
        {
            search = Clean(search);
            using var db = _context.CreateConnection();
            var rows = await db.QueryAsync<StaffMemberDTO>(
                @"SELECT u.UserId AS Id, u.FullName, u.Email, u.Username, u.IsActive,
                         (SELECT COUNT(*) FROM Loans l
                          WHERE l.UserId = u.UserId AND l.ReturnedAt IS NULL) AS BooksOut,
                         CAST(CASE WHEN EXISTS (SELECT 1 FROM Loans l
                                                WHERE l.UserId = u.UserId AND l.ReturnedAt IS NULL
                                                  AND l.DueDate < CAST(SYSDATETIME() AS DATE))
                                   THEN 1 ELSE 0 END AS BIT) AS HasOverdue,
                         COALESCE((SELECT SUM(f.Amount) FROM Fines f
                                   JOIN Loans l ON l.LoanId = f.LoanId
                                   WHERE l.UserId = u.UserId AND f.IsPaid = 0), 0) AS UnpaidFines
                  FROM Users u
                  WHERE u.[Role] = 'member'
                    AND u.ApprovalStatus = 'approved'
                    AND (@search IS NULL
                         OR u.FullName LIKE N'%' + @search + N'%'
                         OR u.Email LIKE N'%' + @search + N'%'
                         OR CAST(u.UserId AS NVARCHAR(20)) = @search)
                  ORDER BY u.FullName",
                new { search });
            return Ok(rows);
        }

        //gikan dri naay gidungag si Aivan ninjas
        [HttpGet("registrations")]
        public async Task<IActionResult> PendingRegistrations()
        {
            using var db = _context.CreateConnection();
            var rows = await db.QueryAsync<PendingRegistrationDTO>(
                @"SELECT UserId AS Id, FullName, Email, Username
          FROM Users
          WHERE [Role] = 'member' AND ApprovalStatus = 'pending'
          ORDER BY UserId");
            return Ok(rows);
        }

        [HttpPost("registrations/{id:int}/approve")]
        public async Task<IActionResult> ApproveRegistration(int id) =>
            (await registrations.DecideAsync(User.GetUserId(), id, true)).ToActionResult();

        [HttpPost("registrations/{id:int}/reject")]
        public async Task<IActionResult> RejectRegistration(int id) =>
            (await registrations.DecideAsync(User.GetUserId(), id, false)).ToActionResult();

        // dri ra taman gi add ni Aivan

        // A staff member or admin adds a member. The account is approved right away.
        [HttpPost("members")]
        public async Task<IActionResult> CreateMember(CreateMemberRequestDTO dto) =>
            (await memberAccounts.CreateAsync(User.GetUserId(), dto)).ToActionResult();

        // Edit a member's name and email, and optionally set a new password.
        [HttpPut("members/{id:int}")]
        public async Task<IActionResult> UpdateMember(int id, UpdateMemberRequestDTO dto) =>
            (await memberAccounts.UpdateAsync(User.GetUserId(), id, dto)).ToActionResult();

        [HttpPut("members/{id:int}/active")]
        public async Task<IActionResult> SetMemberActive(int id, SetActiveRequestDTO dto)
        {
            using var db = _context.CreateConnection();
            var changed = await db.ExecuteAsync(
                "UPDATE Users SET IsActive = @IsActive WHERE UserId = @id AND [Role] = 'member'",
                new { dto.IsActive, id });
            if (changed == 0) return NotFound(new { message = "Member not found." });

            var name = await db.ExecuteScalarAsync<string?>(
                "SELECT FullName FROM Users WHERE UserId = @id", new { id });
            await activity.LogAsync(User.GetUserId(),
                $"{(dto.IsActive ? "Reactivated" : "Deactivated")} member account of {name}");
            return Ok(new { message = dto.IsActive ? "Member reactivated." : "Member deactivated." });
        }

        // ───────────── ISSUE / RETURN (screens 11 and 12) ─────────────

        // Book picker for the Issue tab (available catalog only)
        [HttpGet("books")]
        public async Task<IActionResult> BookPicker(string? search)
        {
            search = Clean(search);
            using var db = _context.CreateConnection();
            var rows = await db.QueryAsync<StaffBookPickerDTO>(
                @"SELECT BookId AS Id, Title, Author, Isbn, AvailableCopies
                  FROM Books
                  WHERE IsArchived = 0
                    AND (@search IS NULL
                         OR Title LIKE N'%' + @search + N'%'
                         OR Author LIKE N'%' + @search + N'%'
                         OR Isbn LIKE N'%' + @search + N'%')
                  ORDER BY Title",
                new { search });
            return Ok(rows);
        }

        [HttpPost("loans")]
        public async Task<IActionResult> Issue(IssueRequestDTO dto)
        {
            using var db = _context.CreateConnection();
            var isActive = await db.QuerySingleOrDefaultAsync<bool?>(
                "SELECT IsActive FROM Users WHERE UserId = @UserId AND [Role] = 'member' AND ApprovalStatus = 'approved'",
                new { dto.UserId });

            if (isActive is null) return NotFound(new { message = "Member not found." });
            if (isActive == false) return Conflict(new { message = "This member account is deactivated." });

            var result = await loanService.BorrowAsync(dto.UserId, dto.BookId);
            if (result.Success)
            {
                var title = await db.ExecuteScalarAsync<string?>(
                    "SELECT Title FROM Books WHERE BookId = @BookId", new { dto.BookId });
                var member = await db.ExecuteScalarAsync<string?>(
                    "SELECT FullName FROM Users WHERE UserId = @UserId", new { dto.UserId });
                await activity.LogAsync(User.GetUserId(), $"Issued \"{title}\" to {member}");
            }
            return result.ToActionResult();
        }

        // Open loans: used by the Return tab search and its summary
        [HttpGet("loans")]
        public async Task<IActionResult> OpenLoans(string? search)
        {
            search = Clean(search);
            using var db = _context.CreateConnection();
            var rows = await db.QueryAsync<StaffLoanRowDTO>(
                @"SELECT l.LoanId, b.BookId AS Id, b.Title, b.Author,
                         u.UserId AS MemberId, u.FullName AS Member,
                         l.BorrowedAt, l.DueDate,
                         CASE WHEN l.DueDate < CAST(SYSDATETIME() AS DATE)
                              THEN DATEDIFF(DAY, l.DueDate, CAST(SYSDATETIME() AS DATE))
                              ELSE 0 END AS DaysLate
                  FROM Loans l
                  JOIN Books b ON b.BookId = l.BookId
                  JOIN Users u ON u.UserId = l.UserId
                  WHERE l.ReturnedAt IS NULL
                    AND (@search IS NULL
                         OR b.Title LIKE N'%' + @search + N'%'
                         OR b.Isbn LIKE N'%' + @search + N'%'
                         OR u.FullName LIKE N'%' + @search + N'%')
                  ORDER BY l.DueDate",
                new { search });

            var rate = loanOptions.Value.FineRatePerDay;
            return Ok(rows.Select(r => new
            {
                r.LoanId,
                r.Id,
                r.Title,
                r.Author,
                r.MemberId,
                r.Member,
                borrowedAt = r.BorrowedAt.ToDisplay(),
                dueDate = r.DueDate.ToDisplay(),
                r.DaysLate,
                projectedFine = r.DaysLate * rate,
                finePerDay = rate,
            }));
        }

        // null = staff may return any member's loan
        [HttpPost("loans/{loanId:int}/return")]
        public async Task<IActionResult> Return(int loanId)
        {
            var result = await loanService.ReturnAsync(loanId, null);
            if (result.Success)
            {
                using var db = _context.CreateConnection();
                var title = await db.ExecuteScalarAsync<string?>(
                    @"SELECT b.Title FROM Loans l JOIN Books b ON b.BookId = l.BookId
                      WHERE l.LoanId = @loanId", new { loanId });
                var member = await db.ExecuteScalarAsync<string?>(
                    @"SELECT u.FullName FROM Loans l JOIN Users u ON u.UserId = l.UserId
                      WHERE l.LoanId = @loanId", new { loanId });
                await activity.LogAsync(User.GetUserId(), $"Returned \"{title}\" from {member}");
            }
            return result.ToActionResult();
        }

        [HttpPost("fines/{fineId:int}/pay")]
        public async Task<IActionResult> PayFine(int fineId)
        {
            using var db = _context.CreateConnection();
            var changed = await db.ExecuteAsync(
                "UPDATE Fines SET IsPaid = 1 WHERE FineId = @fineId AND IsPaid = 0",
                new { fineId });
            if (changed > 0) return Ok(new { message = "Fine marked as paid." });

            var exists = await db.ExecuteScalarAsync<int>(
                "SELECT COUNT(1) FROM Fines WHERE FineId = @fineId", new { fineId });
            return exists == 0
                ? NotFound(new { message = "Fine not found." })
                : Conflict(new { message = "This fine is already paid." });
        }

        // ───────────── MANAGE BOOKS (screen 13) ─────────────

        [HttpGet("books/all")]
        public async Task<IActionResult> AllBooks(string? search)
        {
            search = Clean(search);
            using var db = _context.CreateConnection();
            var rows = await db.QueryAsync<StaffBookRowDTO>(
                @"SELECT b.BookId AS Id, b.Title, b.Author, b.Isbn,
                         b.CategoryId, c.Name AS Category,
                         b.TotalCopies, b.AvailableCopies, b.IsArchived
                  FROM Books b
                  JOIN Categories c ON c.CategoryId = b.CategoryId
                  WHERE (@search IS NULL
                         OR b.Title LIKE N'%' + @search + N'%'
                         OR b.Author LIKE N'%' + @search + N'%'
                         OR b.Isbn LIKE N'%' + @search + N'%')
                  ORDER BY b.Title",
                new { search });
            return Ok(rows);
        }

        [HttpPost("books")]
        public async Task<IActionResult> AddBook(BookRequestDTO dto)
        {
            var error = await ValidateBookAsync(dto);
            if (error is not null) return BadRequest(new { message = error });

            using var db = _context.CreateConnection();
            try
            {
                // A new book starts with every copy available
                var id = await db.ExecuteScalarAsync<int>(
                    @"INSERT INTO Books (Title, Author, Isbn, CategoryId, TotalCopies, AvailableCopies)
                      OUTPUT INSERTED.BookId
                      VALUES (@Title, @Author, @Isbn, @CategoryId, @TotalCopies, @TotalCopies)",
                    new
                    {
                        Title = dto.Title.Trim(),
                        Author = dto.Author.Trim(),
                        Isbn = dto.Isbn.Trim(),
                        dto.CategoryId,
                        dto.TotalCopies
                    });
                await activity.LogAsync(User.GetUserId(),
                    $"Added {dto.TotalCopies} {(dto.TotalCopies == 1 ? "copy" : "copies")} of \"{dto.Title.Trim()}\"");
                return StatusCode(201, new { id, message = "Book added." });
            }
            catch (SqlException ex) when (ex.Number is 2627 or 2601)
            {
                return Conflict(new { message = "A book with that ISBN already exists." });
            }
        }

        [HttpPut("books/{id:int}")]
        public async Task<IActionResult> EditBook(int id, BookRequestDTO dto)
        {
            var error = await ValidateBookAsync(dto);
            if (error is not null) return BadRequest(new { message = error });

            using var db = _context.CreateConnection();
            try
            {
                // Changing TotalCopies moves AvailableCopies by the same amount
                var changed = await db.ExecuteAsync(
                    @"UPDATE Books
                      SET Title = @Title, Author = @Author, Isbn = @Isbn, CategoryId = @CategoryId,
                          AvailableCopies = AvailableCopies + (@TotalCopies - TotalCopies),
                          TotalCopies = @TotalCopies
                      WHERE BookId = @id",
                    new
                    {
                        Title = dto.Title.Trim(),
                        Author = dto.Author.Trim(),
                        Isbn = dto.Isbn.Trim(),
                        dto.CategoryId,
                        dto.TotalCopies,
                        id
                    });
                if (changed == 0) return NotFound(new { message = "Book not found." });
                await activity.LogAsync(User.GetUserId(), $"Edited book \"{dto.Title.Trim()}\"");
                return Ok(new { message = "Book updated." });
            }
            catch (SqlException ex) when (ex.Number is 2627 or 2601)
            {
                return Conflict(new { message = "A book with that ISBN already exists." });
            }
            catch (SqlException ex) when (ex.Number == 547)
            {
                // The CHECK on Books rejected it: fewer total copies than are on loan
                return Conflict(new { message = "Total copies cannot be lower than the number currently on loan." });
            }
        }

        private async Task<string?> ValidateBookAsync(BookRequestDTO dto)
        {
            if (string.IsNullOrWhiteSpace(dto.Title) || string.IsNullOrWhiteSpace(dto.Author)
                || string.IsNullOrWhiteSpace(dto.Isbn))
                return "Title, author and ISBN are required.";
            if (dto.TotalCopies < 1)
                return "Copies must be at least 1.";

            using var db = _context.CreateConnection();
            var categoryExists = await db.ExecuteScalarAsync<int>(
                "SELECT COUNT(1) FROM Categories WHERE CategoryId = @CategoryId", new { dto.CategoryId });
            return categoryExists == 0 ? "Choose a valid category." : null;
        }

        // ───────────── REPORTS (screen 15) ─────────────
        // from / to are optional (yyyy-MM-dd) and filter by the date the book was borrowed.

        [HttpGet("reports/active-loans")]
        public async Task<IActionResult> ActiveLoansReport(DateTime? from, DateTime? to)
        {
            using var db = _context.CreateConnection();
            var rows = await db.QueryAsync<ActiveLoanReportDTO>(
                @"SELECT l.LoanId, u.FullName AS Member, b.Title, l.DueDate
                  FROM Loans l
                  JOIN Users u ON u.UserId = l.UserId
                  JOIN Books b ON b.BookId = l.BookId
                  WHERE l.ReturnedAt IS NULL
                    AND (@from IS NULL OR l.BorrowedAt >= @from)
                    AND (@to IS NULL OR l.BorrowedAt <= @to)
                  ORDER BY l.DueDate",
                new { from, to });
            return Ok(rows.Select(r => new { r.LoanId, r.Member, r.Title, dueDate = r.DueDate.ToDisplay() }));
        }

        // Overdue is "right now", so the date range does not apply
        [HttpGet("reports/overdue")]
        public async Task<IActionResult> OverdueReport()
        {
            using var db = _context.CreateConnection();
            var rows = await db.QueryAsync<OverdueReportDTO>(
                @"SELECT l.LoanId, u.FullName AS Member, b.Title,
                         DATEDIFF(DAY, l.DueDate, CAST(SYSDATETIME() AS DATE)) AS DaysLate
                  FROM Loans l
                  JOIN Users u ON u.UserId = l.UserId
                  JOIN Books b ON b.BookId = l.BookId
                  WHERE l.ReturnedAt IS NULL AND l.DueDate < CAST(SYSDATETIME() AS DATE)
                  ORDER BY DaysLate DESC");
            return Ok(rows);
        }

        [HttpGet("reports/popular")]
        public async Task<IActionResult> PopularReport(DateTime? from, DateTime? to)
        {
            using var db = _context.CreateConnection();
            var rows = await db.QueryAsync<PopularBookDTO>(
                @"SELECT TOP (5) b.BookId AS Id, b.Title, COUNT(*) AS TimesBorrowed
                  FROM Loans l
                  JOIN Books b ON b.BookId = l.BookId
                  WHERE (@from IS NULL OR l.BorrowedAt >= @from)
                    AND (@to IS NULL OR l.BorrowedAt <= @to)
                  GROUP BY b.BookId, b.Title
                  ORDER BY COUNT(*) DESC",
                new { from, to });
            return Ok(rows);
        }
    }
}