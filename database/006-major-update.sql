-- 006: Major update (ID numbers, borrow/return requests, library settings)
-- Run this once on BookNestDb after 005. Safe to run again: every step checks first.
-- Nothing is deleted or changed in existing rows.
--   1. [User].IdNumber        new column: school/staff ID number (e.g. 2024-0336), unique when filled in
--   2. LoanRequest            new table: borrow and return requests sent by members
--   3. LibrarySetting         new table: ONE row with loan days, fine per day, max books per member
USE BookNestDb;
GO

/* ---------- 1. ID number ----------
   Members and staff log in with their ID number. Their Username column is kept equal to it,
   so the old username login keeps working. Existing accounts stay NULL until staff edit them. */
IF COL_LENGTH(N'dbo.[User]', N'IdNumber') IS NULL
    ALTER TABLE dbo.[User] ADD IdNumber NVARCHAR(20) NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_User_IdNumber')
    CREATE UNIQUE INDEX UX_User_IdNumber ON dbo.[User](IdNumber) WHERE IdNumber IS NOT NULL;
GO

/* ---------- 2. Borrow / return requests ----------
   Type 'borrow': BookId is the wanted book, LoanId is NULL.
   Type 'return': LoanId is the loan to close, BookId is that loan's book.
   Status: pending -> approved (staff or admin approved it, the loan was created or closed). */
IF OBJECT_ID(N'dbo.LoanRequest', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.LoanRequest (
        RequestId   INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_LoanRequest PRIMARY KEY,
        UserId      INT           NOT NULL CONSTRAINT FK_LoanRequest_User REFERENCES dbo.[User](UserId),
        BookId      INT           NOT NULL CONSTRAINT FK_LoanRequest_Book REFERENCES dbo.Book(BookId),
        LoanId      INT           NULL     CONSTRAINT FK_LoanRequest_Loan REFERENCES dbo.Loan(LoanId),
        [Type]      NVARCHAR(10)  NOT NULL CONSTRAINT CK_LoanRequest_Type CHECK ([Type] IN ('borrow', 'return')),
        [Status]    NVARCHAR(10)  NOT NULL CONSTRAINT DF_LoanRequest_Status DEFAULT 'pending'
                                  CONSTRAINT CK_LoanRequest_Status CHECK ([Status] IN ('pending', 'approved')),
        RequestedAt DATETIME2(0)  NOT NULL CONSTRAINT DF_LoanRequest_RequestedAt DEFAULT SYSDATETIME(),
        DecidedAt   DATETIME2(0)  NULL,
        DecidedBy   INT           NULL     CONSTRAINT FK_LoanRequest_DecidedBy REFERENCES dbo.[User](UserId)
    );
    -- a member cannot have two pending requests of the same kind for the same book
    CREATE UNIQUE INDEX UX_LoanRequest_OnePending ON dbo.LoanRequest(UserId, BookId, [Type]) WHERE [Status] = 'pending';
    CREATE INDEX IX_LoanRequest_Pending ON dbo.LoanRequest([Status], [Type], RequestedAt);
END
GO

/* ---------- 3. Library settings (exactly one row, SettingId = 1) ----------
   Replaces the LoanSettings values in appsettings.json while the app runs.
   appsettings.json is only used if this table or row is missing. */
IF OBJECT_ID(N'dbo.LibrarySetting', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.LibrarySetting (
        SettingId       INT           NOT NULL CONSTRAINT PK_LibrarySetting PRIMARY KEY
                                      CONSTRAINT CK_LibrarySetting_OneRow CHECK (SettingId = 1),
        LoanDays        INT           NOT NULL CONSTRAINT CK_LibrarySetting_LoanDays CHECK (LoanDays >= 1),
        FineRatePerDay  DECIMAL(10,2) NOT NULL CONSTRAINT CK_LibrarySetting_Fine CHECK (FineRatePerDay >= 0),
        MaxActiveLoans  INT           NOT NULL CONSTRAINT CK_LibrarySetting_MaxLoans CHECK (MaxActiveLoans >= 1)
    );
END
GO
IF NOT EXISTS (SELECT 1 FROM dbo.LibrarySetting)
    INSERT INTO dbo.LibrarySetting (SettingId, LoanDays, FineRatePerDay, MaxActiveLoans) VALUES (1, 14, 5.00, 5);
GO
