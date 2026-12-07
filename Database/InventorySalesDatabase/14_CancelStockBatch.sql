/* Individual batch cancellation. Run after 13_CancelTransactions.sql.
   Batch history stays in the database and used batches cannot be cancelled. */
USE InventorySalesDB;
GO
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO
IF COL_LENGTH('dbo.StockBatches', 'IsCancelled') IS NULL
    ALTER TABLE dbo.StockBatches ADD IsCancelled bit NOT NULL CONSTRAINT DF_StockBatches_IsCancelled DEFAULT (0);
IF COL_LENGTH('dbo.StockBatches', 'CancelledAt') IS NULL
    ALTER TABLE dbo.StockBatches ADD CancelledAt datetime2 NULL;
IF COL_LENGTH('dbo.StockBatches', 'CancelledByUserId') IS NULL
    ALTER TABLE dbo.StockBatches ADD CancelledByUserId int NULL;
IF COL_LENGTH('dbo.StockBatches', 'CancellationReason') IS NULL
    ALTER TABLE dbo.StockBatches ADD CancellationReason nvarchar(250) NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_key_columns
               WHERE parent_object_id = OBJECT_ID(N'dbo.StockBatches')
                 AND parent_column_id = COLUMNPROPERTY(OBJECT_ID(N'dbo.StockBatches'), N'CancelledByUserId', 'ColumnId')
                 AND referenced_object_id = OBJECT_ID(N'dbo.Users')
                 AND referenced_column_id = COLUMNPROPERTY(OBJECT_ID(N'dbo.Users'), N'UserId', 'ColumnId'))
    ALTER TABLE dbo.StockBatches WITH CHECK ADD CONSTRAINT FK_StockBatches_CancelledByUserId
        FOREIGN KEY (CancelledByUserId) REFERENCES dbo.Users(UserId);
GO
CREATE OR ALTER PROCEDURE dbo.usp_CancelStockBatch
    @StockBatchId int,
    @UserId int,
    @Reason nvarchar(250)
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    SET @Reason = NULLIF(TRIM(@Reason), N'');
    IF @Reason IS NULL THROW 50022, 'Enter a reason for cancellation.', 1;
    BEGIN TRY
        BEGIN TRANSACTION;
        /* Coordinate stock changes with the Razor application and other stock operations. */
        DECLARE @StockLock int;
        EXEC @StockLock = sys.sp_getapplock @Resource='InventorySales.Stock', @LockMode='Exclusive', @LockOwner='Transaction', @LockTimeout=10000;
        IF @StockLock < 0 THROW 50026, 'Unable to lock stock. Please try again.', 1;

        IF NOT EXISTS (SELECT 1 FROM dbo.Users WITH (UPDLOCK, HOLDLOCK)
                       WHERE UserId = @UserId AND Role = N'Administrator' AND IsActive = 1)
            THROW 50023, 'An active administrator is required.', 1;
        DECLARE @Cancelled bit, @Received int, @Remaining int;
        SELECT @Cancelled=IsCancelled, @Received=QuantityReceived, @Remaining=QuantityRemaining
        FROM dbo.StockBatches WITH (UPDLOCK, HOLDLOCK) WHERE StockBatchId=@StockBatchId;
        IF @Cancelled IS NULL THROW 50020, 'Stock batch not found.', 1;
        IF @Cancelled = 1 THROW 50021, 'This stock batch is already cancelled.', 1;
        IF @Remaining <> @Received OR EXISTS (SELECT 1 FROM dbo.SaleItemBatches WHERE StockBatchId=@StockBatchId)
            THROW 50025, 'This batch cannot be cancelled because its stock has been used or changed.', 1;
        UPDATE dbo.StockBatches SET IsCancelled=1, CancelledAt=GETDATE(), CancelledByUserId=@UserId,
            CancellationReason=@Reason, QuantityRemaining=0 WHERE StockBatchId=@StockBatchId;
        COMMIT TRANSACTION;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
        THROW;
    END CATCH
END;
GO

/* Support a receipt where one or more untouched batches were cancelled earlier.
   Preserve earlier batch cancellation details; mark the remaining batches cancelled. */
CREATE OR ALTER PROCEDURE dbo.usp_CancelStockReceipt
    @StockReceiptId int,
    @UserId int,
    @Reason nvarchar(250)
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    SET @Reason = NULLIF(TRIM(@Reason), N'');
    IF @Reason IS NULL THROW 50022, 'Enter a reason for cancellation.', 1;
    BEGIN TRY
        BEGIN TRANSACTION;
        /* Coordinate stock changes with the Razor application and other stock operations. */
        DECLARE @StockLock int;
        EXEC @StockLock = sys.sp_getapplock @Resource='InventorySales.Stock', @LockMode='Exclusive', @LockOwner='Transaction', @LockTimeout=10000;
        IF @StockLock < 0 THROW 50026, 'Unable to lock stock. Please try again.', 1;

        IF NOT EXISTS (SELECT 1 FROM dbo.Users WITH (UPDLOCK, HOLDLOCK)
                       WHERE UserId = @UserId AND Role = N'Administrator' AND IsActive = 1)
            THROW 50023, 'An active administrator is required.', 1;
        DECLARE @Cancelled bit;
        SELECT @Cancelled=IsCancelled FROM dbo.StockReceipts WITH (UPDLOCK, HOLDLOCK)
        WHERE StockReceiptId=@StockReceiptId;
        IF @Cancelled IS NULL THROW 50020, 'Stock receipt not found.', 1;
        IF @Cancelled = 1 THROW 50021, 'This stock receipt is already cancelled.', 1;
        SELECT StockBatchId, QuantityReceived, QuantityRemaining, IsCancelled INTO #Batches
        FROM dbo.StockBatches WITH (UPDLOCK, HOLDLOCK) WHERE StockReceiptId=@StockReceiptId;
        IF NOT EXISTS (SELECT 1 FROM #Batches)
            THROW 50025, 'This receipt has no batches and requires manual review.', 1;
        IF EXISTS (SELECT 1 FROM #Batches WHERE (IsCancelled=0 AND QuantityRemaining<>QuantityReceived)
                                              OR (IsCancelled=1 AND QuantityRemaining<>0))
           OR EXISTS (SELECT 1 FROM #Batches b JOIN dbo.SaleItemBatches a ON a.StockBatchId=b.StockBatchId)
            THROW 50025, 'This receipt cannot be cancelled because its stock has been used or changed.', 1;
        UPDATE b SET QuantityRemaining=0, IsCancelled=1, CancelledAt=GETDATE(),
                     CancelledByUserId=@UserId, CancellationReason=@Reason
        FROM dbo.StockBatches b JOIN #Batches t ON t.StockBatchId=b.StockBatchId WHERE t.IsCancelled=0;
        UPDATE dbo.StockReceipts SET IsCancelled=1, CancelledAt=GETDATE(),
            CancelledByUserId=@UserId, CancellationReason=@Reason WHERE StockReceiptId=@StockReceiptId;
        COMMIT TRANSACTION;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
        THROW;
    END CATCH
END;
GO

/* A cancelled batch must never receive restored stock. */
CREATE OR ALTER PROCEDURE dbo.usp_CancelSale
    @SaleId int,
    @UserId int,
    @Reason nvarchar(250)
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    SET @Reason = NULLIF(TRIM(@Reason), N'');
    IF @Reason IS NULL THROW 50022, 'Enter a reason for cancellation.', 1;

    BEGIN TRY
        BEGIN TRANSACTION;
        /* Coordinate stock changes with the Razor application and other stock operations. */
        DECLARE @StockLock int;
        EXEC @StockLock = sys.sp_getapplock @Resource='InventorySales.Stock', @LockMode='Exclusive', @LockOwner='Transaction', @LockTimeout=10000;
        IF @StockLock < 0 THROW 50026, 'Unable to lock stock. Please try again.', 1;

        IF NOT EXISTS (SELECT 1 FROM dbo.Users WITH (UPDLOCK, HOLDLOCK)
                       WHERE UserId = @UserId AND Role = N'Administrator' AND IsActive = 1)
            THROW 50023, 'An active administrator is required.', 1;

        DECLARE @Cancelled bit;
        SELECT @Cancelled = IsCancelled FROM dbo.Sales WITH (UPDLOCK, HOLDLOCK) WHERE SaleId = @SaleId;
        IF @Cancelled IS NULL THROW 50020, 'Sale not found.', 1;
        IF @Cancelled = 1 THROW 50021, 'This sale is already cancelled.', 1;

        /* An old or incomplete sale without matching allocations cannot be safely restored. */
        IF NOT EXISTS (SELECT 1 FROM dbo.SaleItems WHERE SaleId = @SaleId)
            THROW 50024, 'Sale stock allocations are incomplete; it cannot be cancelled automatically.', 1;
        IF EXISTS (
            SELECT 1 FROM dbo.SaleItems i
            OUTER APPLY (SELECT SUM(CONVERT(bigint, a.QuantityUsed)) AS Allocated
                         FROM dbo.SaleItemBatches a WHERE a.SaleItemId = i.SaleItemId) x
            WHERE i.SaleId = @SaleId AND ISNULL(x.Allocated, 0) <> i.Quantity)
            THROW 50024, 'Sale stock allocations are incomplete; it cannot be cancelled automatically.', 1;
        IF EXISTS (
            SELECT 1 FROM dbo.SaleItems i
            JOIN dbo.SaleItemBatches a ON a.SaleItemId = i.SaleItemId
            JOIN dbo.StockBatches b ON b.StockBatchId = a.StockBatchId
            WHERE i.SaleId = @SaleId AND b.ProductId <> i.ProductId)
            THROW 50024, 'Sale stock allocations do not match the products.', 1;

        SELECT a.StockBatchId, SUM(CONVERT(bigint, a.QuantityUsed)) AS QuantityToRestore
        INTO #Restore
        FROM dbo.SaleItems i JOIN dbo.SaleItemBatches a ON a.SaleItemId = i.SaleItemId
        WHERE i.SaleId = @SaleId
        GROUP BY a.StockBatchId;

        /* Lock the same stock rows used by sale creation. Check before updating any row. */
        IF EXISTS (
            SELECT 1 FROM #Restore r JOIN dbo.StockBatches b WITH (UPDLOCK, HOLDLOCK) ON b.StockBatchId = r.StockBatchId
            WHERE b.IsCancelled = 1 OR CONVERT(bigint, b.QuantityRemaining) + r.QuantityToRestore > b.QuantityReceived)
            THROW 50024, 'The sale cannot be restored to a cancelled batch or exceed the received quantity.', 1;

        UPDATE b SET QuantityRemaining = CONVERT(int, CONVERT(bigint, b.QuantityRemaining) + r.QuantityToRestore)
        FROM dbo.StockBatches b JOIN #Restore r ON r.StockBatchId = b.StockBatchId;

        UPDATE dbo.Sales SET IsCancelled = 1, CancelledAt = GETDATE(),
            CancelledByUserId = @UserId, CancellationReason = @Reason WHERE SaleId = @SaleId;
        COMMIT TRANSACTION;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
        THROW;
    END CATCH
END;
GO

/* Include cancellation history in the batch list. */
CREATE OR ALTER PROCEDURE dbo.StockBatch_GetAll AS
SELECT b.StockBatchId,b.StockReceiptId,b.ProductId,p.ProductName,s.SupplierName,b.QuantityReceived,b.QuantityRemaining,b.UnitCost,b.ExpiryDate,b.CreatedAt,
       b.IsCancelled,b.CancelledAt,b.CancellationReason,u.FullName AS CancelledByName
FROM dbo.StockBatches b
JOIN dbo.Products p ON p.ProductId=b.ProductId
JOIN dbo.StockReceipts r ON r.StockReceiptId=b.StockReceiptId
JOIN dbo.Suppliers s ON s.SupplierId=r.SupplierId
LEFT JOIN dbo.Users u ON u.UserId=b.CancelledByUserId
ORDER BY CASE WHEN b.ExpiryDate IS NULL THEN 1 ELSE 0 END,b.ExpiryDate,b.StockBatchId;
GO
