/* 17_PerformanceOptimization.sql
   Adds covering indexes, persisted SaleDay column for indexable daily report grouping,
   and bounds unfiltered dbo.usp_Sale_GetAll to recent rows while eliminating scalar subqueries. */
USE InventorySalesDB;
GO
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

IF COL_LENGTH(N'dbo.Sales', N'SaleDay') IS NULL
    ALTER TABLE dbo.Sales ADD SaleDay AS CONVERT(date, SaleDate) PERSISTED;
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Sales_IsCancelled_SaleDate' AND object_id = OBJECT_ID(N'dbo.Sales'))
    CREATE NONCLUSTERED INDEX IX_Sales_IsCancelled_SaleDate
    ON dbo.Sales (IsCancelled, SaleDate DESC, SaleId DESC)
    INCLUDE (SoldByUserId, TotalAmount, CancelledAt, CancelledByUserId, CancellationReason);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Sales_IsCancelled_SaleDay' AND object_id = OBJECT_ID(N'dbo.Sales'))
    CREATE NONCLUSTERED INDEX IX_Sales_IsCancelled_SaleDay
    ON dbo.Sales (IsCancelled, SaleDay DESC)
    INCLUDE (TotalAmount);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_SaleItems_SaleId' AND object_id = OBJECT_ID(N'dbo.SaleItems'))
    CREATE NONCLUSTERED INDEX IX_SaleItems_SaleId
    ON dbo.SaleItems (SaleId)
    INCLUDE (ProductId, Quantity, UnitPrice, LineTotal);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_StockBatches_ProductId_Remaining_Expiry' AND object_id = OBJECT_ID(N'dbo.StockBatches'))
    CREATE NONCLUSTERED INDEX IX_StockBatches_ProductId_Remaining_Expiry
    ON dbo.StockBatches (ProductId, QuantityRemaining, ExpiryDate)
    INCLUDE (UnitCost);
GO

/* Bound unfiltered history to recent @Limit rows (default 200) and count items only for returned sales. */
CREATE OR ALTER PROCEDURE dbo.usp_Sale_GetAll
    @FromDate date = NULL,
    @ToDate date = NULL,
    @Limit int = 200
AS
BEGIN
    SET NOCOUNT ON;

    IF @FromDate IS NULL AND @ToDate IS NULL
    BEGIN
        SELECT TOP (@Limit)
               s.SaleId,
               s.SaleDate,
               u.FullName AS SoldBy,
               s.TotalAmount,
               s.IsCancelled,
               s.CancelledAt,
               s.CancellationReason,
               c.FullName AS CancelledByName,
               (SELECT COUNT(*) FROM dbo.SaleItems si WHERE si.SaleId = s.SaleId) AS ItemCount
        FROM dbo.Sales s
        JOIN dbo.Users u ON u.UserId = s.SoldByUserId
        LEFT JOIN dbo.Users c ON c.UserId = s.CancelledByUserId
        ORDER BY s.SaleDate DESC, s.SaleId DESC;
        RETURN;
    END

    SELECT s.SaleId,
           s.SaleDate,
           u.FullName AS SoldBy,
           s.TotalAmount,
           s.IsCancelled,
           s.CancelledAt,
           s.CancellationReason,
           c.FullName AS CancelledByName,
           ISNULL(ic.ItemCount, 0) AS ItemCount
    FROM dbo.Sales s
    JOIN dbo.Users u ON u.UserId = s.SoldByUserId
    LEFT JOIN dbo.Users c ON c.UserId = s.CancelledByUserId
    LEFT JOIN (
        SELECT SaleId, COUNT(*) AS ItemCount
        FROM dbo.SaleItems
        GROUP BY SaleId
    ) ic ON ic.SaleId = s.SaleId
    WHERE (@FromDate IS NULL OR s.SaleDate >= @FromDate)
      AND (@ToDate IS NULL OR s.SaleDate < DATEADD(day, 1, @ToDate))
    ORDER BY s.SaleDate DESC, s.SaleId DESC;
END
GO
