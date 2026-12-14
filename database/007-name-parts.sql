-- 007: Names are typed as First, Middle and Last name.
-- FullName stays and is always filled in as "First Middle Last", so every screen that shows names keeps working.
-- Old accounts have empty name parts until someone edits them.
USE BookNestDb;
GO
IF COL_LENGTH(N'dbo.[User]', N'FirstName') IS NULL
    ALTER TABLE dbo.[User] ADD FirstName NVARCHAR(50) NULL;
GO
IF COL_LENGTH(N'dbo.[User]', N'MiddleName') IS NULL
    ALTER TABLE dbo.[User] ADD MiddleName NVARCHAR(50) NULL;
GO
IF COL_LENGTH(N'dbo.[User]', N'LastName') IS NULL
    ALTER TABLE dbo.[User] ADD LastName NVARCHAR(50) NULL;
GO
