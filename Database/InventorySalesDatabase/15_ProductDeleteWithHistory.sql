/* Permanently delete a product and its related inventory and sale lines.
   Unrelated items in the same receipt or sale remain. Run after script 14. */
USE InventorySalesDB;
GO
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO
CREATE OR ALTER PROCEDURE dbo.Product_DeleteWithHistory
    @ProductId int
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    BEGIN TRY
        BEGIN TRANSACTION;
        /* Coordinate with sales and cancellations in both applications. */
        DECLARE @StockLock int;
        EXEC @StockLock = sys.sp_getapplock @Resource='InventorySales.Stock', @LockMode='Exclusive', @LockOwner='Transaction', @LockTimeout=10000;
        IF @StockLock < 0 THROW 50026, 'Unable to lock stock. Please try again.', 1;

        IF NOT EXISTS (SELECT 1 FROM dbo.Products WITH (UPDLOCK, HOLDLOCK) WHERE ProductId=@ProductId)
            THROW 50020, 'Product not found.', 1;

        /* Do not remove another product's allocation if old data is inconsistent. */
        IF EXISTS (
            SELECT 1 FROM dbo.SaleItemBatches a
            JOIN dbo.SaleItems i ON i.SaleItemId=a.SaleItemId
            JOIN dbo.StockBatches b ON b.StockBatchId=a.StockBatchId
            WHERE (i.ProductId=@ProductId OR b.ProductId=@ProductId)
              AND i.ProductId<>b.ProductId)
            THROW 50028, 'This product has inconsistent stock allocations and requires manual review.', 1;

        SELECT DISTINCT SaleId INTO #AffectedSales FROM dbo.SaleItems WHERE ProductId=@ProductId;
        SELECT DISTINCT StockReceiptId INTO #AffectedReceipts FROM dbo.StockBatches WHERE ProductId=@ProductId;

        DELETE a FROM dbo.SaleItemBatches a JOIN dbo.SaleItems i ON i.SaleItemId=a.SaleItemId
        WHERE i.ProductId=@ProductId;
        DELETE FROM dbo.SaleItems WHERE ProductId=@ProductId;

        /* Keep other products in mixed sales and recalculate their totals. */
        UPDATE s SET TotalAmount=x.TotalAmount
        FROM dbo.Sales s JOIN #AffectedSales a ON a.SaleId=s.SaleId
        CROSS APPLY (SELECT SUM(CONVERT(decimal(18,2), i.LineTotal)) AS TotalAmount
                     FROM dbo.SaleItems i WHERE i.SaleId=s.SaleId) x
        WHERE x.TotalAmount IS NOT NULL;
        DELETE s FROM dbo.Sales s JOIN #AffectedSales a ON a.SaleId=s.SaleId
        WHERE NOT EXISTS (SELECT 1 FROM dbo.SaleItems i WHERE i.SaleId=s.SaleId);

        DELETE FROM dbo.StockBatches WHERE ProductId=@ProductId;
        DELETE r FROM dbo.StockReceipts r JOIN #AffectedReceipts a ON a.StockReceiptId=r.StockReceiptId
        WHERE NOT EXISTS (SELECT 1 FROM dbo.StockBatches b WHERE b.StockReceiptId=r.StockReceiptId);
        DELETE FROM dbo.Products WHERE ProductId=@ProductId;
        COMMIT TRANSACTION;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
        THROW;
    END CATCH
END;
GO
