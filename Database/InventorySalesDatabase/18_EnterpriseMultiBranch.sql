/* 18_EnterpriseMultiBranch.sql
   Adds enterprise Multi-Branch / Warehouse support, inter-branch FEFO stock transfers,
   and branch-aware inventory/sales/receipt stored procedures. Safe to re-run. */
USE InventorySalesDB;
GO
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

IF OBJECT_ID(N'dbo.Branches', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Branches (
        BranchId int IDENTITY(1,1) NOT NULL PRIMARY KEY,
        BranchCode nvarchar(20) NOT NULL UNIQUE,
        BranchName nvarchar(150) NOT NULL,
        Country nvarchar(80) NOT NULL DEFAULT N'Rwanda',
        City nvarchar(80) NOT NULL DEFAULT N'Kigali',
        Address nvarchar(250) NULL,
        CurrencyCode nvarchar(10) NOT NULL DEFAULT N'RWF',
        TimeZoneId nvarchar(80) NOT NULL DEFAULT N'Africa/Kigali',
        IsWarehouse bit NOT NULL DEFAULT 0,
        IsActive bit NOT NULL DEFAULT 1,
        CreatedAt datetime2 NOT NULL DEFAULT GETDATE()
    );
END;
GO

/* Seed default global branch network if table is empty */
IF NOT EXISTS (SELECT 1 FROM dbo.Branches)
BEGIN
    INSERT INTO dbo.Branches (BranchCode, BranchName, Country, City, Address, CurrencyCode, TimeZoneId, IsWarehouse, IsActive) VALUES
    (N'KGL-HQ', N'Kigali Main Supermarket', N'Rwanda', N'Kigali',  N'KN 4 Ave, Nyarugenge',     N'RWF', N'Africa/Kigali',  0, 1),
    (N'KGL-WH', N'Kigali Central Warehouse',N'Rwanda', N'Kigali',  N'Gikondo Industrial Zone',  N'RWF', N'Africa/Kigali',  1, 1),
    (N'MUS-01', N'Musanze Retail Branch',   N'Rwanda', N'Musanze', N'Musanze Main Street',      N'RWF', N'Africa/Kigali',  0, 1),
    (N'NBO-01', N'Nairobi Regional Hub',    N'Kenya',  N'Nairobi', N'Industrial Area, Nairobi', N'USD', N'Africa/Nairobi', 1, 1);
END;
GO

/* Link existing operational tables to Branches (defaulting existing rows to BranchId = 1 / HQ) */
IF COL_LENGTH(N'dbo.Users', N'DefaultBranchId') IS NULL
    ALTER TABLE dbo.Users ADD DefaultBranchId int NULL REFERENCES dbo.Branches(BranchId);
GO

IF COL_LENGTH(N'dbo.StockReceipts', N'BranchId') IS NULL
    ALTER TABLE dbo.StockReceipts ADD BranchId int NOT NULL CONSTRAINT DF_StockReceipts_BranchId DEFAULT 1 REFERENCES dbo.Branches(BranchId);
GO

IF COL_LENGTH(N'dbo.StockBatches', N'BranchId') IS NULL
    ALTER TABLE dbo.StockBatches ADD BranchId int NOT NULL CONSTRAINT DF_StockBatches_BranchId DEFAULT 1 REFERENCES dbo.Branches(BranchId);
GO

IF COL_LENGTH(N'dbo.Sales', N'BranchId') IS NULL
    ALTER TABLE dbo.Sales ADD BranchId int NOT NULL CONSTRAINT DF_Sales_BranchId DEFAULT 1 REFERENCES dbo.Branches(BranchId);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_StockBatches_Branch_Product_Expiry' AND object_id = OBJECT_ID(N'dbo.StockBatches'))
    CREATE NONCLUSTERED INDEX IX_StockBatches_Branch_Product_Expiry
    ON dbo.StockBatches (BranchId, ProductId, ExpiryDate)
    INCLUDE (QuantityRemaining, UnitCost);
GO

IF OBJECT_ID(N'dbo.StockTransfers', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.StockTransfers (
        StockTransferId int IDENTITY(1,1) NOT NULL PRIMARY KEY,
        TransferNumber nvarchar(40) NOT NULL UNIQUE,
        FromBranchId int NOT NULL REFERENCES dbo.Branches(BranchId),
        ToBranchId int NOT NULL REFERENCES dbo.Branches(BranchId),
        Status nvarchar(20) NOT NULL DEFAULT N'Completed' CHECK (Status IN (N'Pending', N'InTransit', N'Completed', N'Cancelled')),
        Notes nvarchar(300) NULL,
        CreatedByUserId int NOT NULL REFERENCES dbo.Users(UserId),
        CreatedAt datetime2 NOT NULL DEFAULT GETDATE(),
        CompletedAt datetime2 NULL,
        CONSTRAINT CK_StockTransfers_DifferentBranches CHECK (FromBranchId <> ToBranchId)
    );
END;
GO

IF OBJECT_ID(N'dbo.StockTransferItems', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.StockTransferItems (
        TransferItemId int IDENTITY(1,1) NOT NULL PRIMARY KEY,
        StockTransferId int NOT NULL REFERENCES dbo.StockTransfers(StockTransferId) ON DELETE CASCADE,
        ProductId int NOT NULL REFERENCES dbo.Products(ProductId),
        SourceBatchId int NOT NULL,
        DestinationBatchId int NOT NULL,
        Quantity int NOT NULL CHECK (Quantity > 0),
        UnitCost decimal(18,2) NOT NULL CHECK (UnitCost >= 0),
        ExpiryDate date NULL
    );
END;
GO

/* Branch procedures */
CREATE OR ALTER PROCEDURE dbo.Branch_GetAll
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @Today date = CAST(GETDATE() AS date);

    SELECT b.BranchId,
           b.BranchCode,
           b.BranchName,
           b.Country,
           b.City,
           b.Address,
           b.CurrencyCode,
           b.TimeZoneId,
           b.IsWarehouse,
           b.IsActive,
           b.CreatedAt,
           COALESCE(inv.AvailableUnits, 0) AS AvailableUnits,
           COALESCE(inv.ActiveBatches, 0) AS ActiveBatches,
           COALESCE(inv.StockValueCost, 0) AS StockValueCost
    FROM dbo.Branches b
    OUTER APPLY (
        SELECT SUM(CONVERT(bigint, sb.QuantityRemaining)) AS AvailableUnits,
               COUNT(*) AS ActiveBatches,
               SUM(CONVERT(decimal(19,2), sb.QuantityRemaining) * sb.UnitCost) AS StockValueCost
        FROM dbo.StockBatches sb
        WHERE sb.BranchId = b.BranchId
          AND sb.IsCancelled = 0
          AND sb.QuantityRemaining > 0
          AND (sb.ExpiryDate IS NULL OR sb.ExpiryDate >= @Today)
    ) inv
    ORDER BY b.IsActive DESC, b.BranchId ASC;
END;
GO

CREATE OR ALTER PROCEDURE dbo.Branch_Save
    @BranchId int = NULL,
    @BranchCode nvarchar(20),
    @BranchName nvarchar(150),
    @Country nvarchar(80),
    @City nvarchar(80),
    @Address nvarchar(250) = NULL,
    @CurrencyCode nvarchar(10) = N'RWF',
    @TimeZoneId nvarchar(80) = N'Africa/Kigali',
    @IsWarehouse bit = 0,
    @IsActive bit = 1,
    @SavedBranchId int OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    SET @BranchCode = UPPER(LTRIM(RTRIM(@BranchCode)));
    SET @BranchName = LTRIM(RTRIM(@BranchName));
    SET @Country = LTRIM(RTRIM(@Country));
    SET @City = LTRIM(RTRIM(@City));
    SET @CurrencyCode = UPPER(LTRIM(RTRIM(@CurrencyCode)));
    SET @Address = NULLIF(LTRIM(RTRIM(@Address)), N'');

    IF NULLIF(@BranchCode, N'') IS NULL OR NULLIF(@BranchName, N'') IS NULL
        THROW 50031, N'Branch code and name are required.', 1;

    IF @BranchId IS NULL OR @BranchId = 0
    BEGIN
        INSERT INTO dbo.Branches (BranchCode, BranchName, Country, City, Address, CurrencyCode, TimeZoneId, IsWarehouse, IsActive)
        VALUES (@BranchCode, @BranchName, @Country, @City, @Address, @CurrencyCode, @TimeZoneId, @IsWarehouse, @IsActive);
        SET @SavedBranchId = SCOPE_IDENTITY();
    END
    ELSE
    BEGIN
        IF NOT EXISTS (SELECT 1 FROM dbo.Branches WHERE BranchId = @BranchId)
            THROW 50032, N'Branch not found.', 1;

        UPDATE dbo.Branches
        SET BranchCode = @BranchCode,
            BranchName = @BranchName,
            Country = @Country,
            City = @City,
            Address = @Address,
            CurrencyCode = @CurrencyCode,
            TimeZoneId = @TimeZoneId,
            IsWarehouse = @IsWarehouse,
            IsActive = @IsActive
        WHERE BranchId = @BranchId;
        SET @SavedBranchId = @BranchId;
    END
END;
GO

CREATE OR ALTER PROCEDURE dbo.Branch_GetInventory
    @BranchId int
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @Today date = CAST(GETDATE() AS date);

    SELECT p.ProductId,
           p.ProductName,
           c.CategoryName,
           p.Unit,
           p.SellingPrice,
           p.ReorderLevel,
           COALESCE(SUM(CASE WHEN sb.ExpiryDate IS NULL OR sb.ExpiryDate >= @Today THEN sb.QuantityRemaining ELSE 0 END), 0) AS AvailableQuantity,
           COALESCE(SUM(CASE WHEN sb.ExpiryDate < @Today THEN sb.QuantityRemaining ELSE 0 END), 0) AS ExpiredQuantity,
           MIN(CASE WHEN sb.QuantityRemaining > 0 AND sb.ExpiryDate >= @Today THEN sb.ExpiryDate END) AS NearestExpiryDate
    FROM dbo.Products p
    JOIN dbo.Categories c ON c.CategoryId = p.CategoryId
    LEFT JOIN dbo.StockBatches sb ON sb.ProductId = p.ProductId
         AND sb.BranchId = @BranchId
         AND sb.IsCancelled = 0
    WHERE p.IsActive = 1
    GROUP BY p.ProductId, p.ProductName, c.CategoryName, p.Unit, p.SellingPrice, p.ReorderLevel
    ORDER BY AvailableQuantity DESC, p.ProductName;
END;
GO

/* Atomic FEFO inter-branch stock transfer preserving batch unit costs & expiry dates */
CREATE OR ALTER PROCEDURE dbo.usp_TransferStock
    @FromBranchId int,
    @ToBranchId int,
    @ProductId int,
    @Quantity int,
    @UserId int,
    @Notes nvarchar(300) = NULL,
    @TransferId int OUTPUT,
    @TransferNumber nvarchar(40) OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    IF @FromBranchId = @ToBranchId
        THROW 50030, N'Source and destination branches must be different.', 1;
    IF @Quantity IS NULL OR @Quantity <= 0
        THROW 50030, N'Transfer quantity must be greater than zero.', 1;

    BEGIN TRY
        BEGIN TRANSACTION;

        DECLARE @StockLock int;
        EXEC @StockLock = sys.sp_getapplock @Resource = 'InventorySales.Stock', @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 10000;
        IF @StockLock < 0 THROW 50026, N'Unable to lock stock. Please try again.', 1;

        DECLARE @FromCode nvarchar(20), @ToCode nvarchar(20);
        SELECT @FromCode = BranchCode FROM dbo.Branches WHERE BranchId = @FromBranchId AND IsActive = 1;
        SELECT @ToCode = BranchCode FROM dbo.Branches WHERE BranchId = @ToBranchId AND IsActive = 1;

        IF @FromCode IS NULL OR @ToCode IS NULL
            THROW 50030, N'Both source and destination branches must exist and be active.', 1;

        IF NOT EXISTS (SELECT 1 FROM dbo.Products WHERE ProductId = @ProductId AND IsActive = 1)
            THROW 50030, N'Selected product does not exist or is inactive.', 1;

        DECLARE @Today date = CAST(GETDATE() AS date);
        SELECT sb.StockBatchId, sb.QuantityRemaining, sb.UnitCost, sb.ExpiryDate, r.SupplierId
        INTO #SourceBatches
        FROM dbo.StockBatches sb WITH (UPDLOCK, HOLDLOCK)
        JOIN dbo.StockReceipts r ON r.StockReceiptId = sb.StockReceiptId
        WHERE sb.BranchId = @FromBranchId
          AND sb.ProductId = @ProductId
          AND sb.IsCancelled = 0
          AND sb.QuantityRemaining > 0
          AND (sb.ExpiryDate IS NULL OR sb.ExpiryDate >= @Today);

        DECLARE @Available int = (SELECT COALESCE(SUM(QuantityRemaining), 0) FROM #SourceBatches);
        IF @Available < @Quantity
        BEGIN
            DECLARE @Err nvarchar(300) = CONCAT(N'Insufficient non-expired stock in ', @FromCode, N'. Available: ', @Available, N', requested: ', @Quantity, N'.');
            THROW 50030, @Err, 1;
        END

        /* Generate unique transfer code */
        DECLARE @NextSeq int = COALESCE((SELECT MAX(StockTransferId) FROM dbo.StockTransfers), 0) + 1;
        SET @TransferNumber = CONCAT(N'TRF-', CONVERT(nvarchar(8), GETDATE(), 112), N'-', RIGHT(CONCAT(N'0000', @NextSeq), 4));

        INSERT INTO dbo.StockTransfers (TransferNumber, FromBranchId, ToBranchId, Status, Notes, CreatedByUserId, CompletedAt)
        VALUES (@TransferNumber, @FromBranchId, @ToBranchId, N'Completed', NULLIF(LTRIM(RTRIM(@Notes)), N''), @UserId, GETDATE());
        SET @TransferId = SCOPE_IDENTITY();

        /* Create receiving receipt header in destination branch so FK and batch cost traceability stay 100% intact */
        DECLARE @SupplierId int = (SELECT TOP 1 SupplierId FROM #SourceBatches ORDER BY CASE WHEN ExpiryDate IS NULL THEN 1 ELSE 0 END, ExpiryDate, StockBatchId);
        INSERT INTO dbo.StockReceipts (SupplierId, ReceivedByUserId, Notes, BranchId)
        VALUES (@SupplierId, @UserId, LEFT(CONCAT(N'Inter-branch transfer ', @TransferNumber, N' from ', @FromCode), 250), @ToBranchId);
        DECLARE @DestReceiptId int = SCOPE_IDENTITY();

        DECLARE @Remaining int = @Quantity;
        DECLARE @SrcBatchId int, @SrcQty int, @UnitCost decimal(18,2), @ExpDate date, @Take int, @DestBatchId int;

        DECLARE cur CURSOR LOCAL FAST_FORWARD FOR
            SELECT StockBatchId, QuantityRemaining, UnitCost, ExpiryDate
            FROM #SourceBatches
            ORDER BY CASE WHEN ExpiryDate IS NULL THEN 1 ELSE 0 END, ExpiryDate, StockBatchId;

        OPEN cur;
        FETCH NEXT FROM cur INTO @SrcBatchId, @SrcQty, @UnitCost, @ExpDate;
        WHILE @@FETCH_STATUS = 0 AND @Remaining > 0
        BEGIN
            SET @Take = CASE WHEN @Remaining < @SrcQty THEN @Remaining ELSE @SrcQty END;

            UPDATE dbo.StockBatches
            SET QuantityRemaining = QuantityRemaining - @Take
            WHERE StockBatchId = @SrcBatchId;

            INSERT INTO dbo.StockBatches (StockReceiptId, ProductId, QuantityReceived, QuantityRemaining, UnitCost, ExpiryDate, BranchId)
            VALUES (@DestReceiptId, @ProductId, @Take, @Take, @UnitCost, @ExpDate, @ToBranchId);
            SET @DestBatchId = SCOPE_IDENTITY();

            INSERT INTO dbo.StockTransferItems (StockTransferId, ProductId, SourceBatchId, DestinationBatchId, Quantity, UnitCost, ExpiryDate)
            VALUES (@TransferId, @ProductId, @SrcBatchId, @DestBatchId, @Take, @UnitCost, @ExpDate);

            SET @Remaining -= @Take;
            FETCH NEXT FROM cur INTO @SrcBatchId, @SrcQty, @UnitCost, @ExpDate;
        END
        CLOSE cur;
        DEALLOCATE cur;

        COMMIT TRANSACTION;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
        THROW;
    END CATCH
END;
GO

CREATE OR ALTER PROCEDURE dbo.Transfer_GetAll
    @BranchId int = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SELECT TOP 200
           t.StockTransferId,
           t.TransferNumber,
           t.FromBranchId,
           fb.BranchCode AS FromBranchCode,
           fb.BranchName AS FromBranchName,
           t.ToBranchId,
           tb.BranchCode AS ToBranchCode,
           tb.BranchName AS ToBranchName,
           t.Status,
           t.Notes,
           u.FullName AS CreatedByName,
           t.CreatedAt,
           t.CompletedAt,
           MIN(p.ProductName) AS ProductName,
           SUM(ti.Quantity) AS TotalQuantity
    FROM dbo.StockTransfers t
    JOIN dbo.Branches fb ON fb.BranchId = t.FromBranchId
    JOIN dbo.Branches tb ON tb.BranchId = t.ToBranchId
    JOIN dbo.Users u ON u.UserId = t.CreatedByUserId
    JOIN dbo.StockTransferItems ti ON ti.StockTransferId = t.StockTransferId
    JOIN dbo.Products p ON p.ProductId = ti.ProductId
    WHERE @BranchId IS NULL OR t.FromBranchId = @BranchId OR t.ToBranchId = @BranchId
    GROUP BY t.StockTransferId, t.TransferNumber, t.FromBranchId, fb.BranchCode, fb.BranchName,
             t.ToBranchId, tb.BranchCode, tb.BranchName, t.Status, t.Notes, u.FullName, t.CreatedAt, t.CompletedAt
    ORDER BY t.CreatedAt DESC, t.StockTransferId DESC;
END;
GO

/* Update Product_GetAll with optional @BranchId filter (backward compatible) */
CREATE OR ALTER PROCEDURE dbo.Product_GetAll
    @SearchTerm NVARCHAR(150) = NULL,
    @CategoryId INT = NULL,
    @BranchId INT = NULL
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @Today DATE = CAST(GETDATE() AS DATE);

    SELECT
        p.ProductId,
        p.CategoryId,
        p.ProductName,
        p.SellingPrice,
        p.Unit,
        p.ReorderLevel,
        p.IsActive,
        c.CategoryName,
        COALESCE(SUM(b.QuantityRemaining), 0) AS AvailableQuantity
    FROM dbo.Products p
    JOIN dbo.Categories c ON c.CategoryId = p.CategoryId
    LEFT JOIN dbo.StockBatches b ON p.ProductId = b.ProductId
        AND b.IsCancelled = 0
        AND (@BranchId IS NULL OR b.BranchId = @BranchId)
        AND (b.ExpiryDate IS NULL OR b.ExpiryDate >= @Today)
    WHERE
        (@SearchTerm IS NULL OR p.ProductName LIKE N'%' + @SearchTerm + N'%')
        AND (@CategoryId IS NULL OR p.CategoryId = @CategoryId)
    GROUP BY
        p.ProductId, p.CategoryId, p.ProductName, p.SellingPrice, p.Unit, p.ReorderLevel, p.IsActive, c.CategoryName
    ORDER BY
        p.ProductName;
END;
GO

/* Update StockReceipt_Create with optional @BranchId (defaults to 1 / HQ) */
CREATE OR ALTER PROCEDURE dbo.StockReceipt_Create
    @SupplierId int,
    @UserId int,
    @Items nvarchar(max),
    @Notes nvarchar(250) = NULL,
    @BranchId int = 1
AS
BEGIN
    SET NOCOUNT ON; SET XACT_ABORT ON;
    SET @BranchId = COALESCE(@BranchId, 1);
    IF NOT EXISTS (SELECT 1 FROM dbo.Branches WHERE BranchId = @BranchId AND IsActive = 1)
        THROW 50006, 'Selected branch is unavailable.', 1;
    IF ISJSON(@Items) <> 1 OR NOT EXISTS (SELECT 1 FROM OPENJSON(@Items))
        THROW 50004, 'Receipt items are required.', 1;

    DECLARE @i TABLE(ProductId int, Quantity int, UnitCost decimal(18,2), ExpiryDate date);
    INSERT @i
    SELECT ProductId, Quantity, UnitCost, ExpiryDate
    FROM OPENJSON(@Items) WITH (
        ProductId int '$.productId',
        Quantity int '$.quantity',
        UnitCost decimal(18,2) '$.unitCost',
        ExpiryDate date '$.expiryDate'
    );

    IF EXISTS (SELECT 1 FROM @i i LEFT JOIN dbo.Products p ON p.ProductId = i.ProductId WHERE p.ProductId IS NULL OR p.IsActive = 0 OR i.Quantity IS NULL OR i.Quantity <= 0 OR i.UnitCost IS NULL OR i.UnitCost < 0)
        THROW 50005, 'Invalid receipt item.', 1;
    IF NOT EXISTS (SELECT 1 FROM dbo.Suppliers WHERE SupplierId = @SupplierId AND IsActive = 1)
        THROW 50006, 'Supplier is unavailable.', 1;

    BEGIN TRAN;
    INSERT dbo.StockReceipts (SupplierId, ReceivedByUserId, Notes, BranchId)
    VALUES (@SupplierId, @UserId, @Notes, @BranchId);
    DECLARE @id int = SCOPE_IDENTITY();

    INSERT dbo.StockBatches (StockReceiptId, ProductId, QuantityReceived, QuantityRemaining, UnitCost, ExpiryDate, BranchId)
    SELECT @id, ProductId, Quantity, Quantity, UnitCost, ExpiryDate, @BranchId FROM @i;
    COMMIT;

    SELECT @id AS StockReceiptId;
END;
GO

/* Update usp_CreateSale with optional @BranchId (if provided, deducts FEFO batches from that branch only) */
CREATE OR ALTER PROCEDURE dbo.usp_CreateSale
    @SoldByUserId int,
    @Items dbo.SaleItemList READONLY,
    @SaleId int OUTPUT,
    @BranchId int = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    BEGIN TRY
        IF EXISTS (SELECT 1 FROM @Items WHERE Quantity <= 0)
            THROW 50001, N'Quantities must be greater than zero.', 1;
        IF NOT EXISTS (SELECT 1 FROM @Items)
            THROW 50001, N'Add at least one product to the sale.', 1;

        IF @BranchId IS NOT NULL AND NOT EXISTS (SELECT 1 FROM dbo.Branches WHERE BranchId = @BranchId AND IsActive = 1)
            THROW 50001, N'Selected branch is not active.', 1;

        BEGIN TRANSACTION;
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

        SELECT b.StockBatchId, b.ProductId, b.QuantityRemaining, b.ExpiryDate
        INTO #Locked
        FROM dbo.StockBatches b WITH (UPDLOCK, HOLDLOCK)
        WHERE b.ProductId IN (SELECT ProductId FROM #Items)
          AND b.IsCancelled = 0
          AND (@BranchId IS NULL OR b.BranchId = @BranchId)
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

        INSERT dbo.Sales (SoldByUserId, TotalAmount, BranchId)
        SELECT @SoldByUserId, SUM(Quantity * UnitPrice), COALESCE(@BranchId, 1) FROM #Items;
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
END;
GO
