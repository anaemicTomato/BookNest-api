using BookNest.Data;
using BookNest.Extensions;
using BookNest.Services;
using Dapper;

namespace BookNest.Services;

public record NewLoan(int LoanId, DateTime DueDate);

public class LoanState
{
    public int LoanId { get; set; }
    public int UserId { get; set; }
    public int BookId { get; set; }
    public DateTime DueDate { get; set; }
    public DateTime? ReturnedAt { get; set; }
}

public class ReturnFine
{
    public int FineId { get; set; }
    public decimal Amount { get; set; }
    public int DaysLate { get; set; }
}

public class ReserveCheck
{
    public bool HasLoan { get; set; }
    public bool HasReservation { get; set; }
    public bool CopyFree { get; set; }
}

public class LoanService(DatabaseConnection _context, SettingsService settingsService)
{
    // Staff approve borrow requests and issue books at the desk. Members no longer borrow directly.
    public async Task<ServiceResult> BorrowAsync(int userId, int bookId)
    {
        var _settings = await settingsService.GetAsync();

        using var db = _context.CreateConnection();
        db.Open();
        using var tx = db.BeginTransaction();   // leaving without Commit() rolls back

        var exists = await db.ExecuteScalarAsync<int>(
            "SELECT COUNT(1) FROM Book WHERE BookId = @bookId AND IsArchived = 0",
            new { bookId }, tx);
        if (exists == 0) return ServiceResult.Fail(404, "Book not found.");

        var alreadyHas = await db.ExecuteScalarAsync<int>(
            "SELECT COUNT(1) FROM Loan WHERE UserId = @userId AND BookId = @bookId AND ReturnedAt IS NULL",
            new { userId, bookId }, tx);
        if (alreadyHas > 0) return ServiceResult.Fail(409, "This member already has this book.");

        var activeLoans = await db.ExecuteScalarAsync<int>(
            "SELECT COUNT(1) FROM Loan WHERE UserId = @userId AND ReturnedAt IS NULL",
            new { userId }, tx);
        if (activeLoans >= _settings.MaxActiveLoans)
            return ServiceResult.Fail(409,
                $"A member can borrow up to {_settings.MaxActiveLoans} books at a time. A book must be returned first.");

        // Takes a copy only if one is free. Copies held for people whose reservation is
        // 'ready' are not free, unless the borrower is the one holding the reservation.
        var took = await db.ExecuteAsync(
            @"UPDATE Book
              SET AvailableCopies = AvailableCopies - 1
              WHERE BookId = @bookId AND IsArchived = 0 AND AvailableCopies > 0
                AND (AvailableCopies > (SELECT COUNT(*) FROM Reservation
                                        WHERE BookId = @bookId AND [Status] = 'ready')
                     OR EXISTS (SELECT 1 FROM Reservation
                                WHERE BookId = @bookId AND UserId = @userId AND [Status] = 'ready'))",
            new { bookId, userId }, tx);
        if (took == 0)
            return ServiceResult.Fail(409, "No copy is available right now. You can reserve this book instead.");

        var loan = await db.QuerySingleAsync<NewLoan>(
            @"INSERT INTO Loan (UserId, BookId, DueDate)
              OUTPUT INSERTED.LoanId, INSERTED.DueDate
              VALUES (@userId, @bookId, DATEADD(DAY, @loanDays, CAST(SYSDATETIME() AS DATE)))",
            new { userId, bookId, loanDays = _settings.LoanDays }, tx);

        // A pending borrow request for this book from this member is now done
        await db.ExecuteAsync(
            @"UPDATE LoanRequest SET [Status] = 'approved', DecidedAt = SYSDATETIME()
              WHERE UserId = @userId AND BookId = @bookId AND [Type] = 'borrow' AND [Status] = 'pending'",
            new { userId, bookId }, tx);

        // Borrowing a book closes this member's own reservation for it
        await db.ExecuteAsync(
            @"UPDATE Reservation SET [Status] = 'fulfilled'
              WHERE UserId = @userId AND BookId = @bookId AND [Status] IN ('ready', 'waiting')",
            new { userId, bookId }, tx);

        tx.Commit();
        return ServiceResult.Ok(new
        {
            loanId = loan.LoanId,
            dueDate = loan.DueDate.ToDisplay(),
            message = $"Borrowed. Due {loan.DueDate.ToDisplay()}.",
        });
    }

    public async Task<ServiceResult> ReserveAsync(int userId, int bookId)
    {
        using var db = _context.CreateConnection();

        var check = await db.QuerySingleOrDefaultAsync<ReserveCheck>(
            @"SELECT
                CAST(CASE WHEN EXISTS (SELECT 1 FROM Loan l
                                       WHERE l.UserId = @userId AND l.BookId = b.BookId AND l.ReturnedAt IS NULL)
                          THEN 1 ELSE 0 END AS BIT) AS HasLoan,
                CAST(CASE WHEN EXISTS (SELECT 1 FROM Reservation r
                                       WHERE r.UserId = @userId AND r.BookId = b.BookId
                                         AND r.[Status] IN ('waiting', 'ready'))
                          THEN 1 ELSE 0 END AS BIT) AS HasReservation,
                CAST(CASE WHEN b.AvailableCopies > (SELECT COUNT(*) FROM Reservation r2
                                                    WHERE r2.BookId = b.BookId AND r2.[Status] = 'ready')
                          THEN 1 ELSE 0 END AS BIT) AS CopyFree
              FROM Book b
              WHERE b.BookId = @bookId AND b.IsArchived = 0",
            new { userId, bookId });

        if (check is null) return ServiceResult.Fail(404, "Book not found.");
        if (check.HasLoan) return ServiceResult.Fail(409, "You already have this book.");
        if (check.HasReservation) return ServiceResult.Fail(409, "You are already on the waiting list for this book.");
        if (check.CopyFree) return ServiceResult.Fail(409, "A copy is available now. You can borrow it instead.");

        await db.ExecuteAsync(
            "INSERT INTO Reservation (UserId, BookId) VALUES (@userId, @bookId)",
            new { userId, bookId });

        var placeInLine = await db.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM Reservation WHERE BookId = @bookId AND [Status] = 'waiting'",
            new { bookId });

        return ServiceResult.Ok(new
        {
            placeInLine,
            message = $"Reserved. You are number {placeInLine} in line.",
        });
    }

    // onlyForUserId: a member can only return their own loans.
    // Pass null from a staff endpoint later so staff can return anyone's book.
    public async Task<ServiceResult> ReturnAsync(int loanId, int? onlyForUserId)
    {
        var _settings = await settingsService.GetAsync();

        using var db = _context.CreateConnection();
        db.Open();
        using var tx = db.BeginTransaction();

        var loan = await db.QuerySingleOrDefaultAsync<LoanState>(
            "SELECT LoanId, UserId, BookId, DueDate, ReturnedAt FROM Loan WHERE LoanId = @loanId",
            new { loanId }, tx);
        if (loan is null || (onlyForUserId is not null && loan.UserId != onlyForUserId))
            return ServiceResult.Fail(404, "Loan not found.");

        var closed = await db.ExecuteAsync(
            @"UPDATE Loan SET ReturnedAt = CAST(SYSDATETIME() AS DATE)
              WHERE LoanId = @loanId AND ReturnedAt IS NULL",
            new { loanId }, tx);
        if (closed == 0) return ServiceResult.Fail(409, "This book was already returned.");

        await db.ExecuteAsync(
            "UPDATE Book SET AvailableCopies = AvailableCopies + 1 WHERE BookId = @bookId",
            new { bookId = loan.BookId }, tx);

        // A pending return request for this loan is now done
        await db.ExecuteAsync(
            @"UPDATE LoanRequest SET [Status] = 'approved', DecidedAt = SYSDATETIME()
              WHERE LoanId = @loanId AND [Type] = 'return' AND [Status] = 'pending'",
            new { loanId }, tx);

        // A fine is created only when the book is late
        await db.ExecuteAsync(
            @"INSERT INTO Fine (LoanId, Amount)
              SELECT LoanId, DATEDIFF(DAY, DueDate, ReturnedAt) * @rate
              FROM Loan
              WHERE LoanId = @loanId AND ReturnedAt > DueDate",
            new { loanId, rate = _settings.FineRatePerDay }, tx);

        var fine = await db.QuerySingleOrDefaultAsync<ReturnFine>(
    @"SELECT f.FineId, f.Amount, DATEDIFF(DAY, l.DueDate, l.ReturnedAt) AS DaysLate
      FROM Fine f JOIN Loan l ON l.LoanId = f.LoanId
      WHERE f.LoanId = @loanId",
    new { loanId }, tx);

        // The first person waiting for this book becomes 'ready' (the copy is held for them)
        await db.ExecuteAsync(
            @"UPDATE Reservation SET [Status] = 'ready'
              WHERE ReservationId = (SELECT TOP (1) ReservationId FROM Reservation
                                     WHERE BookId = @bookId AND [Status] = 'waiting'
                                     ORDER BY ReservedAt)
                AND (SELECT AvailableCopies FROM Book WHERE BookId = @bookId)
                    > (SELECT COUNT(*) FROM Reservation WHERE BookId = @bookId AND [Status] = 'ready')",
            new { bookId = loan.BookId }, tx);

        tx.Commit();
        return ServiceResult.Ok(new
        {
            returnedLate = fine is not null,
            daysLate = fine?.DaysLate ?? 0,
            fineAmount = fine?.Amount ?? 0m,
            fineId = fine?.FineId,
        });
    }
}