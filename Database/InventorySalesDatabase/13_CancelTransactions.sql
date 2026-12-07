/* Cancel incorrect transactions without deleting their history.
   Run once on existing databases; safe to run again.
   New databases can run this after the other numbered setup scripts. */
USE InventorySalesDB;
GO
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

IF COL_LENGTH('dbo.Sales', 'IsCancelled') IS NULL
    ALTER TABLE dbo.Sales ADD IsCancelled bit NOT NULL CONSTRAINT DF_Sales_IsCancelled DEFAULT (0);
IF COL_LENGTH('dbo.Sales', 'CancelledAt') IS NULL
    ALTER TABLE dbo.Sales ADD CancelledAt datetime2 NULL;
IF COL_LENGTH('dbo.Sales', 'CancelledByUserId') IS NULL
    ALTER TABLE dbo.Sales ADD CancelledByUserId int NULL;
IF COL_LENGTH('dbo.Sales', 'CancellationReason') IS NULL
    ALTER TABLE dbo.Sales ADD CancellationReason nvarchar(250) NULL;
GO
IF COL_LENGTH('dbo.StockReceipts', 'IsCancelled') IS NULL
    ALTER TABLE dbo.StockReceipts ADD IsCancelled bit NOT NULL CONSTRAINT DF_StockReceipts_IsCancelled DEFAULT (0);
IF COL_LENGTH('dbo.StockReceipts', 'CancelledAt') IS NULL
    ALTER TABLE dbo.StockReceipts ADD CancelledAt datetime2 NULL;
IF COL_LENGTH('dbo.StockReceipts', 'CancelledByUserId') IS NULL
    ALTER TABLE dbo.StockReceipts ADD CancelledByUserId int NULL;
IF COL_LENGTH('dbo.StockReceipts', 'CancellationReason') IS NULL
    ALTER TABLE dbo.StockReceipts ADD CancellationReason nvarchar(250) NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_key_columns
               WHERE parent_object_id = OBJECT_ID(N'dbo.Sales')
                 AND parent_column_id = COLUMNPROPERTY(OBJECT_ID(N'dbo.Sales'), N'CancelledByUserId', 'ColumnId')
                 AND referenced_object_id = OBJECT_ID(N'dbo.Users')
                 AND referenced_column_id = COLUMNPROPERTY(OBJECT_ID(N'dbo.Users'), N'UserId', 'ColumnId'))
    ALTER TABLE dbo.Sales WITH CHECK ADD CONSTRAINT FK_Sales_CancelledByUserId FOREIGN KEY (CancelledByUserId) REFERENCES dbo.Users(UserId);
IF NOT EXISTS (SELECT 1 FROM sys.foreign_key_columns
               WHERE parent_object_id = OBJECT_ID(N'dbo.StockReceipts')
                 AND parent_column_id = COLUMNPROPERTY(OBJECT_ID(N'dbo.StockReceipts'), N'CancelledByUserId', 'ColumnId')
                 AND referenced_object_id = OBJECT_ID(N'dbo.Users')
                 AND referenced_column_id = COLUMNPROPERTY(OBJECT_ID(N'dbo.Users'), N'UserId', 'ColumnId'))
    ALTER TABLE dbo.StockReceipts WITH CHECK ADD CONSTRAINT FK_StockReceipts_CancelledByUserId FOREIGN KEY (CancelledByUserId) REFERENCES dbo.Users(UserId);
GO

/* Restore the exact batch quantities used by a sale, once only.
   Sales and stock changes commit together, preserving the sale and allocations. */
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
            WHERE CONVERT(bigint, b.QuantityRemaining) + r.QuantityToRestore > b.QuantityReceived)
            THROW 50024, 'Restoring this sale would exceed the quantity originally received.', 1;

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

/* A receipt can be cancelled only while every batch is untouched.
   Set its batch quantities to zero while keeping the receipt and batches for history. */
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
        SELECT @Cancelled = IsCancelled FROM dbo.StockReceipts WITH (UPDLOCK, HOLDLOCK)
        WHERE StockReceiptId = @StockReceiptId;
        IF @Cancelled IS NULL THROW 50020, 'Stock receipt not found.', 1;
        IF @Cancelled = 1 THROW 50021, 'This stock receipt is already cancelled.', 1;

        SELECT StockBatchId, QuantityReceived, QuantityRemaining INTO #Batches
        FROM dbo.StockBatches WITH (UPDLOCK, HOLDLOCK) WHERE StockReceiptId = @StockReceiptId;
        IF NOT EXISTS (SELECT 1 FROM #Batches)
            THROW 50025, 'This receipt has no batches and requires manual review.', 1;
        IF EXISTS (SELECT 1 FROM #Batches WHERE QuantityRemaining <> QuantityReceived)
           OR EXISTS (SELECT 1 FROM #Batches b JOIN dbo.SaleItemBatches a ON a.StockBatchId = b.StockBatchId)
            THROW 50025, 'This receipt cannot be cancelled because its stock has been used or changed.', 1;

        UPDATE b SET QuantityRemaining = 0 FROM dbo.StockBatches b JOIN #Batches t ON t.StockBatchId = b.StockBatchId;
        UPDATE dbo.StockReceipts SET IsCancelled = 1, CancelledAt = GETDATE(),
            CancelledByUserId = @UserId, CancellationReason = @Reason WHERE StockReceiptId = @StockReceiptId;
        COMMIT TRANSACTION;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
        THROW;
    END CATCH
END;
GO

/* Update existing report procedures to exclude cancelled sales. */
CREATE OR ALTER PROCEDURE dbo.Sale_GetAll @FromDate date=NULL,@ToDate date=NULL AS SELECT * FROM dbo.Sales WHERE IsCancelled=0 AND (@FromDate IS NULL OR SaleDate>=@FromDate) AND (@ToDate IS NULL OR SaleDate<DATEADD(day,1,@ToDate)) ORDER BY SaleDate DESC;
GO

CREATE OR ALTER PROCEDURE dbo.Dashboard_GetSummary AS SELECT COALESCE(SUM(TotalAmount),0) TodaySales,COUNT(*) TodaySaleCount FROM dbo.Sales WHERE IsCancelled=0 AND SaleDate>=CONVERT(date,GETDATE()) AND SaleDate<DATEADD(day,1,CONVERT(date,GETDATE()));
GO

CREATE OR ALTER PROCEDURE dbo.usp_Sale_GetAll @FromDate date = NULL, @ToDate date = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SELECT s.SaleId, s.SaleDate, u.FullName AS SoldBy, s.TotalAmount,
           s.IsCancelled, s.CancelledAt, s.CancellationReason,
           (SELECT FullName FROM dbo.Users WHERE UserId = s.CancelledByUserId) AS CancelledByName,
           (SELECT COUNT(*) FROM dbo.SaleItems si WHERE si.SaleId = s.SaleId) AS ItemCount
    FROM dbo.Sales s
    JOIN dbo.Users u ON u.UserId = s.SoldByUserId
    WHERE (@FromDate IS NULL OR s.SaleDate >= @FromDate)
      AND (@ToDate IS NULL OR s.SaleDate < DATEADD(day, 1, @ToDate))
    ORDER BY s.SaleDate DESC, s.SaleId DESC;
END
GO

CREATE OR ALTER PROCEDURE dbo.usp_Sale_GetDetails @SaleId int
AS
BEGIN
    SET NOCOUNT ON;
    SELECT s.SaleId, s.SaleDate, u.FullName AS SoldBy, s.TotalAmount,
           s.IsCancelled, s.CancelledAt, s.CancellationReason,
           (SELECT FullName FROM dbo.Users WHERE UserId = s.CancelledByUserId) AS CancelledByName
    FROM dbo.Sales s
    JOIN dbo.Users u ON u.UserId = s.SoldByUserId
    WHERE s.SaleId = @SaleId;

    SELECT si.SaleItemId, p.ProductName, si.Quantity, si.UnitPrice, si.LineTotal,
           sib.StockBatchId, sib.QuantityUsed, sb.ExpiryDate
    FROM dbo.SaleItems si
    JOIN dbo.Products p ON p.ProductId = si.ProductId
    LEFT JOIN dbo.SaleItemBatches sib ON sib.SaleItemId = si.SaleItemId
    LEFT JOIN dbo.StockBatches sb ON sb.StockBatchId = sib.StockBatchId
    WHERE si.SaleId = @SaleId
    ORDER BY si.SaleItemId, sb.ExpiryDate;
END
GO

CREATE OR ALTER PROCEDURE dbo.usp_Dashboard_Summary
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @Today date = CAST(GETDATE() AS date);
    SELECT COUNT(*) AS SalesCount, ISNULL(SUM(TotalAmount), 0) AS TotalAmount
    FROM dbo.Sales
    WHERE IsCancelled = 0 AND SaleDate >= @Today AND SaleDate < DATEADD(day, 1, @Today);
END
GO

CREATE OR ALTER PROCEDURE dbo.usp_Report_Sales @FromDate date = NULL, @ToDate date = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SET @ToDate = ISNULL(@ToDate, CAST(GETDATE() AS date));
    SET @FromDate = ISNULL(@FromDate, DATEADD(day, -30, @ToDate));

    SELECT CAST(SaleDate AS date) AS SaleDay, COUNT(*) AS SalesCount, SUM(TotalAmount) AS TotalAmount
    FROM dbo.Sales
    WHERE IsCancelled = 0 AND SaleDate >= @FromDate AND SaleDate < DATEADD(day, 1, @ToDate)
    GROUP BY CAST(SaleDate AS date)
    ORDER BY SaleDay DESC;

    SELECT p.ProductName, SUM(si.Quantity) AS QuantitySold, SUM(si.LineTotal) AS Revenue
    FROM dbo.SaleItems si
    JOIN dbo.Sales s ON s.SaleId = si.SaleId
    JOIN dbo.Products p ON p.ProductId = si.ProductId
    WHERE s.IsCancelled = 0 AND s.SaleDate >= @FromDate AND s.SaleDate < DATEADD(day, 1, @ToDate)
    GROUP BY p.ProductName
    ORDER BY Revenue DESC;
END
GO

CREATE OR ALTER PROCEDURE dbo.usp_Dashboard_FinancialSummary
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @Today date = CONVERT(date, GETDATE());
    DECLARE @Start date = DATEFROMPARTS(YEAR(@Today), MONTH(@Today), 1);
    DECLARE @Sales decimal(19,2), @Cost decimal(19,2), @Expired decimal(19,2), @Missing int;

    SELECT @Sales = COALESCE(SUM(CONVERT(decimal(19,2), TotalAmount)), 0)
    FROM dbo.Sales
    WHERE IsCancelled = 0 AND SaleDate >= @Start AND SaleDate < DATEADD(day, 1, @Today);

    SELECT @Cost = COALESCE(SUM(CONVERT(decimal(19,2), allocation.QuantityUsed) * batch.UnitCost), 0)
    FROM dbo.Sales sale
    JOIN dbo.SaleItems item ON item.SaleId = sale.SaleId
    JOIN dbo.SaleItemBatches allocation ON allocation.SaleItemId = item.SaleItemId
    JOIN dbo.StockBatches batch ON batch.StockBatchId = allocation.StockBatchId
    WHERE sale.IsCancelled = 0 AND sale.SaleDate >= @Start AND sale.SaleDate < DATEADD(day, 1, @Today);

    /* An incomplete allocation means the recorded purchase cost is not complete. */
    SELECT @Missing = COUNT(*)
    FROM dbo.Sales sale
    JOIN dbo.SaleItems item ON item.SaleId = sale.SaleId
    OUTER APPLY (SELECT SUM(CONVERT(bigint, QuantityUsed)) AS Allocated
                 FROM dbo.SaleItemBatches WHERE SaleItemId = item.SaleItemId) a
    WHERE sale.IsCancelled = 0 AND sale.SaleDate >= @Start AND sale.SaleDate < DATEADD(day, 1, @Today)
      AND COALESCE(a.Allocated, 0) <> item.Quantity;

    /* A sale without item records has no traceable purchase costs. */
    SELECT @Missing = @Missing + COUNT(*)
    FROM dbo.Sales sale
    WHERE sale.IsCancelled = 0 AND sale.SaleDate >= @Start AND sale.SaleDate < DATEADD(day, 1, @Today)
      AND NOT EXISTS (SELECT 1 FROM dbo.SaleItems item WHERE item.SaleId = sale.SaleId);

    /* Expiry loss is estimated from units still recorded on batches that expired this month. */
    SELECT @Expired = COALESCE(SUM(CONVERT(decimal(19,2), QuantityRemaining) * UnitCost), 0)
    FROM dbo.StockBatches
    WHERE ExpiryDate >= @Start AND ExpiryDate < @Today AND QuantityRemaining > 0;

    SELECT @Start AS PeriodStart, @Today AS AsOfDate, @Sales AS SalesValue,
           @Cost AS SoldStockCost, @Expired AS EstimatedExpiryCost, @Missing AS MissingCostItems;
END;
GO

/* Use the same stock lock as the Razor application. */
CREATE OR ALTER PROCEDURE dbo.usp_CreateSale
    @SoldByUserId int,
    @Items dbo.SaleItemList READONLY,
    @SaleId int OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    BEGIN TRY
        IF EXISTS (SELECT 1 FROM @Items WHERE Quantity <= 0)
            THROW 50001, N'Quantities must be greater than zero.', 1;
        IF NOT EXISTS (SELECT 1 FROM @Items)
            THROW 50001, N'Add at least one product to the sale.', 1;

        BEGIN TRANSACTION;
        /* Coordinate stock changes with the Razor application and other stock operations. */
        DECLARE @StockLock int;
        EXEC @StockLock = sys.sp_getapplock @Resource='InventorySales.Stock', @LockMode='Exclusive', @LockOwner='Transaction', @LockTimeout=10000;
        IF @StockLock < 0 THROW 50026, 'Unable to lock stock. Please try again.', 1;


        CREATE TABLE #Items (ProductId int PRIMARY KEY, Quantity int NOT NULL,
                             UnitPrice decimal(18,2) NOT NULL, ProductName nvarchar(150) NOT NULL);

        INSERT #Items (ProductId, Quantity, UnitPrice, ProductName)
        SELECT i.ProductId, SUM(i.Quantity), p.SellingPrice, p.ProductName
        FROM @Items i
        JOIN dbo.Products p ON p.ProductId = i.ProductId AND p.IsActive = 1
        GROUP BY i.ProductId, p.SellingPrice, p.ProductName;

        IF (SELECT COUNT(DISTINCT ProductId) FROM @Items) <> (SELECT COUNT(*) FROM #Items)
            THROW 50001, N'One or more products do not exist or are inactive.', 1;

        /* Lock the eligible batches so competing sales cannot take the same stock. */
        SELECT b.StockBatchId, b.ProductId, b.QuantityRemaining, b.ExpiryDate
        INTO #Locked
        FROM dbo.StockBatches b WITH (UPDLOCK, HOLDLOCK)
        WHERE b.ProductId IN (SELECT ProductId FROM #Items)
          AND b.QuantityRemaining > 0
          AND (b.ExpiryDate IS NULL OR b.ExpiryDate >= CAST(GETDATE() AS date));

        DECLARE @Msg nvarchar(400);
        SELECT TOP (1) @Msg = CONCAT(N'Insufficient stock for ', i.ProductName,
               N'. Available: ', ISNULL(a.Qty, 0), N', requested: ', i.Quantity, N'.')
        FROM #Items i
        OUTER APPLY (SELECT SUM(l.QuantityRemaining) AS Qty FROM #Locked l WHERE l.ProductId = i.ProductId) a
        WHERE i.Quantity > ISNULL(a.Qty, 0)
        ORDER BY i.ProductName;
        IF @Msg IS NOT NULL THROW 50001, @Msg, 1;

        INSERT dbo.Sales (SoldByUserId, TotalAmount)
        SELECT @SoldByUserId, SUM(Quantity * UnitPrice) FROM #Items;
        SET @SaleId = SCOPE_IDENTITY();

        CREATE TABLE #ItemMap (SaleItemId int NOT NULL, ProductId int NOT NULL);
        INSERT dbo.SaleItems (SaleId, ProductId, Quantity, UnitPrice)
        OUTPUT inserted.SaleItemId, inserted.ProductId INTO #ItemMap (SaleItemId, ProductId)
        SELECT @SaleId, ProductId, Quantity, UnitPrice FROM #Items;

        ;WITH Ordered AS (
            SELECT l.StockBatchId, l.ProductId, l.QuantityRemaining,
                   SUM(l.QuantityRemaining) OVER (
                       PARTITION BY l.ProductId
                       ORDER BY CASE WHEN l.ExpiryDate IS NULL THEN 1 ELSE 0 END, l.ExpiryDate, l.StockBatchId
                       ROWS UNBOUNDED PRECEDING) AS CumQty
            FROM #Locked l)
        SELECT o.StockBatchId, m.SaleItemId,
               CASE WHEN o.CumQty - o.QuantityRemaining >= i.Quantity THEN 0
                    WHEN o.CumQty <= i.Quantity THEN o.QuantityRemaining
                    ELSE i.Quantity - (o.CumQty - o.QuantityRemaining) END AS QtyUsed
        INTO #Alloc
        FROM Ordered o
        JOIN #Items i ON i.ProductId = o.ProductId
        JOIN #ItemMap m ON m.ProductId = o.ProductId;

        INSERT dbo.SaleItemBatches (SaleItemId, StockBatchId, QuantityUsed)
        SELECT SaleItemId, StockBatchId, QtyUsed FROM #Alloc WHERE QtyUsed > 0;

        UPDATE b SET b.QuantityRemaining = b.QuantityRemaining - a.QtyUsed
        FROM dbo.StockBatches b
        JOIN #Alloc a ON a.StockBatchId = b.StockBatchId
        WHERE a.QtyUsed > 0;

        COMMIT TRANSACTION;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
        THROW;
    END CATCH
END
GO
