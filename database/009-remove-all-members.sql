/* ============================================================
   BookNest - REMOVE ALL MEMBERS for a fresh start.   !! CANNOT BE UNDONE !!
   Deletes every account with the role 'member' and everything that belongs to them:
   borrow/return requests, fines, loans (history included), reservations and their activity log lines.
   Kept: staff and admin accounts, books, categories, settings.
   Book copy counts are recalculated afterwards.
   Tip: back up the database first (SSMS -> right-click BookNestDb -> Tasks -> Back Up).
   ============================================================ */
USE BookNestDb;
GO

BEGIN TRANSACTION;

DECLARE @members TABLE (UserId INT PRIMARY KEY);
INSERT INTO @members SELECT UserId FROM [User] WHERE [Role] = 'member';

DELETE FROM LoanRequest WHERE UserId IN (SELECT UserId FROM @members);
DELETE FROM Fine        WHERE LoanId IN (SELECT LoanId FROM Loan WHERE UserId IN (SELECT UserId FROM @members));
DELETE FROM Loan        WHERE UserId IN (SELECT UserId FROM @members);
DELETE FROM Reservation WHERE UserId IN (SELECT UserId FROM @members);
DELETE FROM ActivityLog WHERE UserId IN (SELECT UserId FROM @members);
DELETE FROM [User]      WHERE UserId IN (SELECT UserId FROM @members);

-- every book is back on the shelf: free copies = total copies - loans still out
UPDATE b SET AvailableCopies = b.TotalCopies - (SELECT COUNT(*) FROM Loan l WHERE l.BookId = b.BookId AND l.ReturnedAt IS NULL)
FROM Book b;

COMMIT TRANSACTION;

SELECT (SELECT COUNT(*) FROM [User] WHERE [Role] = 'member') AS MembersLeft,
       (SELECT COUNT(*) FROM Loan) AS LoansLeft;
GO
