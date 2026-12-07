/* 16_TotpMfa.sql
   Adds authenticator-based TOTP MFA columns and stored procedures to dbo.Users.
   Safe to re-run on an existing InventorySalesDB database. */
USE InventorySalesDB;
GO
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

IF COL_LENGTH(N'dbo.Users', N'TotpSecret') IS NULL
    ALTER TABLE dbo.Users ADD TotpSecret nvarchar(128) NULL;
GO

IF COL_LENGTH(N'dbo.Users', N'TotpEnabled') IS NULL
    ALTER TABLE dbo.Users ADD TotpEnabled bit NOT NULL CONSTRAINT DF_Users_TotpEnabled DEFAULT 0;
GO

IF COL_LENGTH(N'dbo.Users', N'TotpEnrolledAt') IS NULL
    ALTER TABLE dbo.Users ADD TotpEnrolledAt datetime2 NULL;
GO

IF COL_LENGTH(N'dbo.Users', N'LastTotpStep') IS NULL
    ALTER TABLE dbo.Users ADD LastTotpStep bigint NULL;
GO

CREATE OR ALTER PROCEDURE dbo.User_GetMfaState
    @UserId int
AS
BEGIN
    SET NOCOUNT ON;
    SELECT UserId, UserName, FullName, Role, IsActive, TotpSecret, TotpEnabled, TotpEnrolledAt, LastTotpStep
    FROM dbo.Users
    WHERE UserId = @UserId;
END;
GO

CREATE OR ALTER PROCEDURE dbo.User_BeginTotpEnrollment
    @UserId int,
    @TotpSecret nvarchar(128)
AS
BEGIN
    SET NOCOUNT ON;
    UPDATE dbo.Users
    SET TotpSecret = @TotpSecret,
        TotpEnabled = 0,
        TotpEnrolledAt = NULL,
        LastTotpStep = NULL
    WHERE UserId = @UserId;
END;
GO

CREATE OR ALTER PROCEDURE dbo.User_CompleteTotpEnrollment
    @UserId int,
    @LastTotpStep bigint
AS
BEGIN
    SET NOCOUNT ON;
    UPDATE dbo.Users
    SET TotpEnabled = 1,
        TotpEnrolledAt = GETDATE(),
        LastTotpStep = @LastTotpStep
    WHERE UserId = @UserId AND TotpSecret IS NOT NULL;
END;
GO

CREATE OR ALTER PROCEDURE dbo.User_UpdateTotpStep
    @UserId int,
    @LastTotpStep bigint
AS
BEGIN
    SET NOCOUNT ON;
    UPDATE dbo.Users
    SET LastTotpStep = @LastTotpStep
    WHERE UserId = @UserId;
END;
GO

CREATE OR ALTER PROCEDURE dbo.User_ResetTotp
    @UserId int
AS
BEGIN
    SET NOCOUNT ON;
    UPDATE dbo.Users
    SET TotpSecret = NULL,
        TotpEnabled = 0,
        TotpEnrolledAt = NULL,
        LastTotpStep = NULL
    WHERE UserId = @UserId;
END;
GO

CREATE OR ALTER PROCEDURE dbo.User_GetAllWithMfa
AS
BEGIN
    SET NOCOUNT ON;
    SELECT UserId, FullName, UserName, Role, IsActive, CreatedAt, TotpEnabled, TotpEnrolledAt
    FROM dbo.Users
    ORDER BY FullName;
END;
GO
