/* ============================================================
   BookNest - demo loans so the admin / staff Reports have something to show
   Use this INSTEAD of 003-demo-data.sql, when the Loans table is empty.
   It does nothing if Loans already has rows.

   Already ran 003, or want to start over? Run these 4 lines first, then this script:
       DELETE FROM Fines;
       DELETE FROM Reservations;
       DELETE FROM Loans;
       UPDATE Books SET AvailableCopies = TotalCopies;

   After it runs (dates are relative to today, so Reports shows them for this month):
   - 2 books are out and on time, 3 are overdue (6, 2 and 1 days late)
   - 4 loans were returned, one of them late with an unpaid 15.00 fine
   - juan is waiting for Frankenstein
   ============================================================ */
USE BookNestDb;
GO

IF NOT EXISTS (SELECT 1 FROM Loans)
BEGIN
    DECLARE @maria INT = (SELECT UserId FROM Users WHERE Username = N'maria');
    DECLARE @juan  INT = (SELECT UserId FROM Users WHERE Username = N'juan');
    DECLARE @noli  INT = (SELECT BookId FROM Books WHERE Isbn = N'ISBN-0001');
    DECLARE @fili  INT = (SELECT BookId FROM Books WHERE Isbn = N'ISBN-0002');
    DECLARE @frank INT = (SELECT BookId FROM Books WHERE Isbn = N'ISBN-0003');
    DECLARE @drac  INT = (SELECT BookId FROM Books WHERE Isbn = N'ISBN-0004');
    DECLARE @tres  INT = (SELECT BookId FROM Books WHERE Isbn = N'ISBN-0005');
    DECLARE @jane  INT = (SELECT BookId FROM Books WHERE Isbn = N'ISBN-0006');
    DECLARE @today DATE = CAST(SYSDATETIME() AS DATE);

    -- books that are out right now (3 of the 5 are overdue)
    INSERT INTO Loans (UserId, BookId, BorrowedAt, DueDate) VALUES
        (@maria, @noli,  DATEADD(DAY, -12, @today), DATEADD(DAY,  2, @today)),
        (@maria, @frank, @today,                    DATEADD(DAY, 14, @today)),
        (@maria, @jane,  DATEADD(DAY, -20, @today), DATEADD(DAY, -6, @today)),
        (@juan,  @fili,  DATEADD(DAY, -16, @today), DATEADD(DAY, -2, @today)),
        (@juan,  @tres,  DATEADD(DAY, -15, @today), DATEADD(DAY, -1, @today));
    UPDATE Books SET AvailableCopies = AvailableCopies - 1
    WHERE BookId IN (@noli, @frank, @jane, @fili, @tres);

    -- books that were already returned
    INSERT INTO Loans (UserId, BookId, BorrowedAt, DueDate, ReturnedAt) VALUES
        (@juan,  @noli, DATEADD(DAY, -10, @today), DATEADD(DAY,  4, @today), DATEADD(DAY, -8, @today)),
        (@maria, @drac, DATEADD(DAY,  -9, @today), DATEADD(DAY,  5, @today), DATEADD(DAY, -4, @today)),
        (@juan,  @jane, DATEADD(DAY, -18, @today), DATEADD(DAY, -4, @today), DATEADD(DAY, -2, @today));

    -- returned 3 days late, with an unpaid fine
    INSERT INTO Loans (UserId, BookId, BorrowedAt, DueDate, ReturnedAt)
    VALUES (@juan, @drac, DATEADD(DAY, -17, @today), DATEADD(DAY, -3, @today), @today);
    INSERT INTO Fines (LoanId, Amount) VALUES (SCOPE_IDENTITY(), 15.00);

    INSERT INTO Reservations (UserId, BookId) VALUES (@juan, @frank);
END
GO
