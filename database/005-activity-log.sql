-- 005: Recent system activity (admin dashboard, screen 16)
-- Run this once on BookNestDb. It only adds a table, nothing is changed or deleted.
-- No foreign key on purpose: the log keeps the person's name as it was, so an entry stays
-- readable even after the account is deleted.
USE BookNestDb;
GO

IF OBJECT_ID(N'dbo.ActivityLog', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.ActivityLog (
        ActivityId  INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_ActivityLog PRIMARY KEY,
        UserId      INT           NULL,
        ActorName   NVARCHAR(100) NOT NULL,
        Description NVARCHAR(300) NOT NULL,
        CreatedAt   DATETIME2(0)  NOT NULL CONSTRAINT DF_ActivityLog_CreatedAt DEFAULT SYSDATETIME()
    );
    CREATE INDEX IX_ActivityLog_CreatedAt ON dbo.ActivityLog (CreatedAt DESC);
END
GO
