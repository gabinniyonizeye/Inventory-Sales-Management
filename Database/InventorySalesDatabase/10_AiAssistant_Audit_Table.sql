/* 10_AiAssistant_Audit_Table.sql
   Audit table for AI Assistant interactions and security alerts.
   Run this script against InventorySalesDB to enable AI audit logging.
   Safe to re-run (idempotent). */
USE InventorySalesDB;
GO
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

IF OBJECT_ID(N'dbo.AiAssistantAudit', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.AiAssistantAudit
    (
        Id              INT IDENTITY(1,1) PRIMARY KEY,
        UserId          NVARCHAR(255) NOT NULL,
        AccessLevel     NVARCHAR(50)  NOT NULL,
        Query           NVARCHAR(MAX) NOT NULL,
        Response        NVARCHAR(MAX) NULL,
        TokenCount      INT           NOT NULL DEFAULT 0,
        IsValid         BIT           NOT NULL DEFAULT 1,
        Success         BIT           NOT NULL DEFAULT 0,
        SecurityAlert   BIT           NOT NULL DEFAULT 0,
        RejectionReason NVARCHAR(250) NULL,
        CreatedAt       DATETIME2     NOT NULL DEFAULT GETDATE()
    );

    CREATE NONCLUSTERED INDEX IX_AiAssistantAudit_UserId
        ON dbo.AiAssistantAudit (UserId)
        INCLUDE (CreatedAt, AccessLevel, SecurityAlert);

    CREATE NONCLUSTERED INDEX IX_AiAssistantAudit_CreatedAt
        ON dbo.AiAssistantAudit (CreatedAt DESC);

    CREATE NONCLUSTERED INDEX IX_AiAssistantAudit_SecurityAlert
        ON dbo.AiAssistantAudit (SecurityAlert, CreatedAt DESC)
        WHERE SecurityAlert = 1;

    PRINT 'AiAssistantAudit table created successfully.';
END
ELSE
BEGIN
    IF COL_LENGTH('dbo.AiAssistantAudit', 'SecurityAlert') IS NULL
        ALTER TABLE dbo.AiAssistantAudit ADD SecurityAlert BIT NOT NULL CONSTRAINT DF_AiAssistantAudit_SecurityAlert DEFAULT 0;

    IF COL_LENGTH('dbo.AiAssistantAudit', 'RejectionReason') IS NULL
        ALTER TABLE dbo.AiAssistantAudit ADD RejectionReason NVARCHAR(250) NULL;

    PRINT 'AiAssistantAudit table already exists (verified columns).';
END
GO
