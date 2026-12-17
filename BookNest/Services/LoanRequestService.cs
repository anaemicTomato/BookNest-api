using BookNest.Data;
using BookNest.DTOs;
using BookNest.Extensions;
using Dapper;
using Microsoft.Data.SqlClient;

namespace BookNest.Services;

public class RequestRow
{
    public int RequestId { get; set; }
    public int UserId { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string? IdNumber { get; set; }
    public int BookId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Author { get; set; } = string.Empty;
    public int? LoanId { get; set; }
    public string Type { get; set; } = string.Empty;
    public DateTime RequestedAt { get; set; }
}

public class BookBrief { public string Title { get; set; } = string.Empty; public int Available { get; set; } }
public class LoanBrief { public int BookId { get; set; } public string Title { get; set; } = string.Empty; }
public class RequestCounts { public int Borrow { get; set; } public int Return { get; set; } }

// Members ask to borrow or return a book. Staff and admins approve the request.
// Approving a request runs the same LoanService code as issuing or returning at the desk.
public class LoanRequestService(DatabaseConnection _context, LoanService loans, ActivityLogger activity)
{
    // ───────────── member side ─────────────

    public async Task<ServiceResult> RequestBorrowAsync(int userId, int bookId)
    {
        using var db = _context.CreateConnection();

        var book = await db.QuerySingleOrDefaultAsync<BookBrief>(
            "SELECT Title, AvailableCopies AS Available FROM Book WHERE BookId = @bookId AND IsArchived = 0",
            new { bookId });
        if (book is null) return ServiceResult.Fail(404, "Book not found.");

        var hasLoan = await db.ExecuteScalarAsync<int>(
            "SELECT COUNT(1) FROM Loan WHERE UserId = @userId AND BookId = @bookId AND ReturnedAt IS NULL",
            new { userId, bookId });
        if (hasLoan > 0) return ServiceResult.Fail(409, "You already have this book.");

        if (book.Available <= 0)
            return ServiceResult.Fail(409, "No copy is available right now. You can reserve this book instead.");

        try
        {
            await db.ExecuteAsync(
                "INSERT INTO LoanRequest (UserId, BookId, [Type]) VALUES (@userId, @bookId, 'borrow')",
                new { userId, bookId });
        }
        catch (SqlException ex) when (ex.Number is 2627 or 2601)
        {
            return ServiceResult.Fail(409, "You already sent a borrow request for this book. Staff will review it.");
        }

        await activity.LogAsync(userId, $"Requested to borrow \"{book.Title}\"");
        return ServiceResult.Ok(new { message = "Borrow request sent. Staff will review it at the library desk." });
    }

    public async Task<ServiceResult> RequestReturnAsync(int userId, int loanId)
    {
        using var db = _context.CreateConnection();

        var loan = await db.QuerySingleOrDefaultAsync<LoanBrief>(
            @"SELECT l.BookId, b.Title FROM Loan l JOIN Book b ON b.BookId = l.BookId
              WHERE l.LoanId = @loanId AND l.UserId = @userId AND l.ReturnedAt IS NULL",
            new { loanId, userId });
        if (loan is null) return ServiceResult.Fail(404, "Loan not found.");

        try
        {
            await db.ExecuteAsync(
                "INSERT INTO LoanRequest (UserId, BookId, LoanId, [Type]) VALUES (@userId, @bookId, @loanId, 'return')",
                new { userId, bookId = loan.BookId, loanId });
        }
        catch (SqlException ex) when (ex.Number is 2627 or 2601)
        {
            return ServiceResult.Fail(409, "You already sent a return request for this book. Staff will review it.");
        }

        await activity.LogAsync(userId, $"Requested to return \"{loan.Title}\"");
        return ServiceResult.Ok(new { message = "Return request sent. Hand the book to the library desk." });
    }

    // A member takes back a request that staff have not handled yet
    public Task<ServiceResult> CancelBorrowAsync(int userId, int requestId) =>
        CancelAsync(userId, "RequestId = @key AND [Type] = 'borrow'", requestId);

    public Task<ServiceResult> CancelReturnAsync(int userId, int loanId) =>
        CancelAsync(userId, "LoanId = @key AND [Type] = 'return'", loanId);

    // "where" is always one of the two fixed strings above, never text from the user
    private async Task<ServiceResult> CancelAsync(int userId, string where, int key)
    {
        using var db = _context.CreateConnection();
        var removed = await db.ExecuteAsync(
            $"DELETE FROM LoanRequest WHERE UserId = @userId AND [Status] = 'pending' AND {where}",
            new { userId, key });

        return removed == 0
            ? ServiceResult.Fail(404, "This request was already handled by staff, so it can no longer be cancelled.")
            : ServiceResult.Ok(new { message = "Request cancelled." });
    }
    // The member's own pending borrow requests (My Books -> Borrow requests tab)
    public async Task<object> GetMyBorrowRequestsAsync(int userId)
    {
        using var db = _context.CreateConnection();
        var rows = await db.QueryAsync<RequestRow>(
            @"SELECT r.RequestId, r.UserId, u.FullName, u.IdNumber, r.BookId, b.Title, b.Author,
                     r.LoanId, r.[Type], r.RequestedAt
              FROM LoanRequest r
              JOIN [User] u ON u.UserId = r.UserId
              JOIN Book b ON b.BookId = r.BookId
              WHERE r.UserId = @userId AND r.[Status] = 'pending' AND r.[Type] = 'borrow'
              ORDER BY r.RequestedAt DESC, r.RequestId DESC",
            new { userId });

        return rows.Select(r => new
        {
            r.RequestId,
            id = r.BookId,
            r.Title,
            r.Author,
            requestedAt = r.RequestedAt.ToDisplay(),
        }).ToList();
    }

    // ───────────── staff side ─────────────

    // Pending requests of one type, grouped by member (the list of accounts in the modal)
    public async Task<object> GetGroupedAsync(string type)
    {
        using var db = _context.CreateConnection();
        var rows = await db.QueryAsync<RequestRow>(
            @"SELECT r.RequestId, r.UserId, u.FullName, u.IdNumber, r.BookId, b.Title, b.Author,
                     r.LoanId, r.[Type], r.RequestedAt
              FROM LoanRequest r
              JOIN [User] u ON u.UserId = r.UserId
              JOIN Book b ON b.BookId = r.BookId
              WHERE r.[Status] = 'pending' AND r.[Type] = @type
              ORDER BY r.RequestedAt, r.RequestId",
            new { type });

        return rows.GroupBy(r => r.UserId).Select(g => new
        {
            userId = g.Key,
            member = g.First().FullName,
            idNumber = g.First().IdNumber,
            requests = g.Select(r => new
            {
                r.RequestId,
                r.BookId,
                r.Title,
                r.Author,
                r.LoanId,
                requestedAt = r.RequestedAt.ToDisplay(),
            }).ToList(),
        }).ToList();
    }

    // Number of accounts with a pending request, for the two counters
    public async Task<object> CountsAsync()
    {
        using var db = _context.CreateConnection();
        var counts = await db.QuerySingleAsync<RequestCounts>(
            @"SELECT
                (SELECT COUNT(DISTINCT UserId) FROM LoanRequest WHERE [Status] = 'pending' AND [Type] = 'borrow') AS Borrow,
                (SELECT COUNT(DISTINCT UserId) FROM LoanRequest WHERE [Status] = 'pending' AND [Type] = 'return') AS [Return]");
        return new { borrow = counts.Borrow, @return = counts.Return };
    }

    public async Task<ServiceResult> ApproveAsync(int staffUserId, List<int> requestIds)
    {
        if (requestIds is null || requestIds.Count == 0)
            return ServiceResult.Fail(400, "Choose at least one request.");

        using var db = _context.CreateConnection();
        var requests = (await db.QueryAsync<RequestRow>(
            @"SELECT r.RequestId, r.UserId, u.FullName, u.IdNumber, r.BookId, b.Title, b.Author,
                     r.LoanId, r.[Type], r.RequestedAt
              FROM LoanRequest r
              JOIN [User] u ON u.UserId = r.UserId
              JOIN Book b ON b.BookId = r.BookId
              WHERE r.RequestId IN @requestIds AND r.[Status] = 'pending'
              ORDER BY r.RequestId",
            new { requestIds })).ToList();

        if (requests.Count == 0)
            return ServiceResult.Fail(409, "These requests were already handled.");

        var approved = 0;
        var failed = new List<string>();

        foreach (var r in requests)
        {
            ServiceResult result;
            if (r.Type == "borrow")
            {
                result = await loans.BorrowAsync(r.UserId, r.BookId);
                // the member already got this book at the desk: the request is simply done
                if (!result.Success && result.StatusCode == 409 && result.Message!.Contains("already has this book"))
                    result = ServiceResult.Ok(new { });
            }
            else
            {
                result = await loans.ReturnAsync(r.LoanId ?? 0, null);
                if (!result.Success && result.StatusCode == 409 && result.Message!.Contains("already returned"))
                    result = ServiceResult.Ok(new { });
            }

            if (!result.Success)
            {
                failed.Add($"\"{r.Title}\": {result.Message}");
                continue;
            }

            await db.ExecuteAsync(
                @"UPDATE LoanRequest
                  SET [Status] = 'approved', DecidedAt = COALESCE(DecidedAt, SYSDATETIME()), DecidedBy = @staffUserId
                  WHERE RequestId = @RequestId",
                new { staffUserId, r.RequestId });

            await activity.LogAsync(staffUserId,
                r.Type == "borrow"
                    ? $"Approved borrow request of \"{r.Title}\" for {r.FullName}"
                    : $"Approved return request of \"{r.Title}\" from {r.FullName}");
            approved++;
        }

        var what = requests[0].Type;
        if (approved == 0)
            return ServiceResult.Fail(409, failed[0]);

        var message = $"Approved {approved} {what} {(approved == 1 ? "request" : "requests")}.";
        if (failed.Count > 0) message += $" Not approved: {string.Join(" ", failed)}";
        return ServiceResult.Ok(new { approved, failed = failed.Count, message });
    }
}
