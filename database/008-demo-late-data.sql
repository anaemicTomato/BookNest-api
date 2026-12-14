/* ============================================================
   BookNest - extra demo data to see overdue books, late returns, fines and requests.
   Run it ONCE (it adds new rows every time). Needs 006 (LoanRequest, LibrarySetting).
   Uses the first 3-4 active members and the first books with free copies it finds.
   Dates are relative to today, so the screens always look current.

   What you get (m1, m2, m3 = the first three members):
   - 3 OVERDUE open loans (20, 5 and 1 days late), 1 due today, 2 on time
   - 2 loans returned late with an UNPAID fine, 1 returned late with a PAID fine
   - 3 loans returned on time (for history and the popular books report)
   - 1 pending BORROW request and 1 pending RETURN request (Issue & Return -> requests)
   ============================================================ */
USE BookNestDb;
GO

SET NOCOUNT ON;
DECLARE @today DATE = CAST(SYSDATETIME() AS DATE);
DECLARE @rate DECIMAL(10,2) = ISNULL((SELECT FineRatePerDay FROM LibrarySetting WHERE SettingId = 1), 5.00);

DECLARE @m TABLE (n INT PRIMARY KEY, id INT);
INSERT INTO @m
SELECT ROW_NUMBER() OVER (ORDER BY UserId), UserId
FROM [User] WHERE [Role] = 'member' AND IsActive = 1 AND ApprovalStatus = 'approved';
DECLARE @mc INT = (SELECT COUNT(*) FROM @m);

DECLARE @b TABLE (n INT PRIMARY KEY, id INT);
INSERT INTO @b
SELECT TOP 13 ROW_NUMBER() OVER (ORDER BY AvailableCopies DESC, BookId), BookId
FROM Book WHERE IsArchived = 0 AND AvailableCopies > 0
ORDER BY AvailableCopies DESC, BookId;

IF @mc < 3 OR (SELECT COUNT(*) FROM @b) < 13
BEGIN
    PRINT 'Not enough members (need 3) or books with free copies (need 13). Nothing was added.';
    RETURN;
END

DECLARE @m1 INT = (SELECT id FROM @m WHERE n = 1), @m2 INT = (SELECT id FROM @m WHERE n = 2),
        @m3 INT = (SELECT id FROM @m WHERE n = 3), @m4 INT = (SELECT id FROM @m WHERE n = ((4 - 1) % @mc) + 1);
DECLARE @b1 INT = (SELECT id FROM @b WHERE n = 1),  @b2 INT = (SELECT id FROM @b WHERE n = 2),
        @b3 INT = (SELECT id FROM @b WHERE n = 3),  @b4 INT = (SELECT id FROM @b WHERE n = 4),
        @b5 INT = (SELECT id FROM @b WHERE n = 5),  @b6 INT = (SELECT id FROM @b WHERE n = 6),
        @b7 INT = (SELECT id FROM @b WHERE n = 7),  @b8 INT = (SELECT id FROM @b WHERE n = 8),
        @b9 INT = (SELECT id FROM @b WHERE n = 9),  @b10 INT = (SELECT id FROM @b WHERE n = 10),
        @b11 INT = (SELECT id FROM @b WHERE n = 11), @b12 INT = (SELECT id FROM @b WHERE n = 12),
        @b13 INT = (SELECT id FROM @b WHERE n = 13);

BEGIN TRANSACTION;

-- Books still out: 3 overdue, 1 due today, 2 on time
INSERT INTO Loan (UserId, BookId, BorrowedAt, DueDate) VALUES
    (@m1, @b1, DATEADD(DAY, -34, @today), DATEADD(DAY, -20, @today)),
    (@m2, @b2, DATEADD(DAY, -19, @today), DATEADD(DAY, -5,  @today)),
    (@m3, @b3, DATEADD(DAY, -15, @today), DATEADD(DAY, -1,  @today)),
    (@m1, @b4, DATEADD(DAY, -10, @today), DATEADD(DAY, 4,   @today)),
    (@m2, @b5, DATEADD(DAY, -14, @today), @today),
    (@m3, @b6, DATEADD(DAY, -2,  @today), DATEADD(DAY, 12,  @today));
UPDATE Book SET AvailableCopies = AvailableCopies - 1 WHERE BookId IN (@b1, @b2, @b3, @b4, @b5, @b6);
DECLARE @returnLoan INT = (SELECT LoanId FROM Loan WHERE UserId = @m1 AND BookId = @b4 AND ReturnedAt IS NULL);

-- Returned late, with a fine (the fine is days late x the fine per day)
DECLARE @l INT;
INSERT INTO Loan (UserId, BookId, BorrowedAt, DueDate, ReturnedAt)
VALUES (@m1, @b7, DATEADD(DAY, -30, @today), DATEADD(DAY, -16, @today), DATEADD(DAY, -10, @today));   -- 6 days late, unpaid
SET @l = SCOPE_IDENTITY();
INSERT INTO Fine (LoanId, Amount, IsPaid) VALUES (@l, 6 * @rate, 0);

INSERT INTO Loan (UserId, BookId, BorrowedAt, DueDate, ReturnedAt)
VALUES (@m2, @b8, DATEADD(DAY, -28, @today), DATEADD(DAY, -14, @today), DATEADD(DAY, -4, @today));    -- 10 days late, paid
SET @l = SCOPE_IDENTITY();
INSERT INTO Fine (LoanId, Amount, IsPaid) VALUES (@l, 10 * @rate, 1);

INSERT INTO Loan (UserId, BookId, BorrowedAt, DueDate, ReturnedAt)
VALUES (@m1, @b10, DATEADD(DAY, -20, @today), DATEADD(DAY, -6, @today), DATEADD(DAY, -3, @today));    -- 3 days late, unpaid
SET @l = SCOPE_IDENTITY();
INSERT INTO Fine (LoanId, Amount, IsPaid) VALUES (@l, 3 * @rate, 0);

-- Returned on time
INSERT INTO Loan (UserId, BookId, BorrowedAt, DueDate, ReturnedAt) VALUES
    (@m3, @b9,  DATEADD(DAY, -25, @today), DATEADD(DAY, -11, @today), DATEADD(DAY, -11, @today)),
    (@m2, @b11, DATEADD(DAY, -12, @today), DATEADD(DAY, 2,   @today), DATEADD(DAY, -8,  @today)),
    (@m3, @b12, DATEADD(DAY, -9,  @today), DATEADD(DAY, 5,   @today), DATEADD(DAY, -1,  @today));

-- Requests waiting for staff: one borrow, one return
INSERT INTO LoanRequest (UserId, BookId, [Type]) VALUES (@m4, @b13, 'borrow');
INSERT INTO LoanRequest (UserId, BookId, LoanId, [Type]) VALUES (@m1, @b4, @returnLoan, 'return');

COMMIT TRANSACTION;
PRINT 'Demo data added.';
GO
