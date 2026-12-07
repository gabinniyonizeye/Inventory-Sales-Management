/* perf/seed_benchmark_data.sql
   Seeds realistic synthetic workload data (200 products, 400 batches, 4,000 sales, 8,000 sale items)
   for reproducible API and SQL performance benchmarking. Safe to re-run (skips if already seeded). */
USE InventorySalesDB;
GO
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO
SET NOCOUNT ON;
SET XACT_ABORT ON;

IF EXISTS (SELECT 1 FROM dbo.Products WHERE ProductName = N'Bench Product 001')
BEGIN
    PRINT N'Benchmark dataset already present.';
    SELECT
        (SELECT COUNT(*) FROM dbo.Products) AS Products,
        (SELECT COUNT(*) FROM dbo.StockBatches) AS StockBatches,
        (SELECT COUNT(*) FROM dbo.Sales) AS Sales,
        (SELECT COUNT(*) FROM dbo.SaleItems) AS SaleItems;
    RETURN;
END;

BEGIN TRANSACTION;

DECLARE @AdminId int = (SELECT TOP 1 UserId FROM dbo.Users WHERE Role = N'Administrator' ORDER BY UserId);
DECLARE @StaffId int = COALESCE((SELECT TOP 1 UserId FROM dbo.Users WHERE Role = N'Sales Staff' ORDER BY UserId), @AdminId);

/* 1. 5 benchmark categories */
DECLARE @i int = 1;
WHILE @i <= 5
BEGIN
    DECLARE @CatName nvarchar(100) = CONCAT(N'Bench Category ', @i);
    IF NOT EXISTS (SELECT 1 FROM dbo.Categories WHERE CategoryName = @CatName)
        INSERT INTO dbo.Categories (CategoryName, Description, IsActive)
        VALUES (@CatName, N'Synthetic benchmark category', 1);
    SET @i += 1;
END;

DECLARE @CatIds TABLE (RowNum int IDENTITY(1,1), CategoryId int);
INSERT INTO @CatIds (CategoryId)
SELECT CategoryId FROM dbo.Categories WHERE CategoryName LIKE N'Bench Category %';

/* 2. 10 benchmark suppliers */
SET @i = 1;
WHILE @i <= 10
BEGIN
    INSERT INTO dbo.Suppliers (SupplierName, Phone, Email, Address, IsActive)
    VALUES (CONCAT(N'Bench Supplier ', FORMAT(@i, '00')), CONCAT(N'07800000', FORMAT(@i, '00')),
            CONCAT(N'benchsup', @i, N'@example.test'), N'Kigali Industrial Zone', 1);
    SET @i += 1;
END;
DECLARE @SupplierId int = (SELECT TOP 1 SupplierId FROM dbo.Suppliers WHERE SupplierName = N'Bench Supplier 01');

/* 3. 200 benchmark products */
SET @i = 1;
WHILE @i <= 200
BEGIN
    DECLARE @Cid int = (SELECT CategoryId FROM @CatIds WHERE RowNum = ((@i - 1) % 5) + 1);
    INSERT INTO dbo.Products (CategoryId, ProductName, SellingPrice, ReorderLevel, Unit, IsActive)
    VALUES (@Cid, CONCAT(N'Bench Product ', FORMAT(@i, '000')), 100 + (@i % 50) * 10, 15, N'Unit', 1);
    SET @i += 1;
END;

DECLARE @ProdIds TABLE (RowNum int IDENTITY(1,1), ProductId int, Price decimal(18,2));
INSERT INTO @ProdIds (ProductId, Price)
SELECT ProductId, SellingPrice FROM dbo.Products WHERE ProductName LIKE N'Bench Product %' ORDER BY ProductId;

/* 4. 40 stock receipts and 400 stock batches (2 batches per product: one near-expiry/dated, one long-dated) */
INSERT INTO dbo.StockReceipts (SupplierId, ReceivedByUserId, ReceivedAt, Notes)
SELECT TOP 40 @SupplierId, @AdminId, DATEADD(day, -30, GETDATE()), N'Benchmark receipt'
FROM sys.all_objects;

DECLARE @ReceiptId int = (SELECT TOP 1 StockReceiptId FROM dbo.StockReceipts WHERE Notes = N'Benchmark receipt');

INSERT INTO dbo.StockBatches (StockReceiptId, ProductId, QuantityReceived, QuantityRemaining, UnitCost, ExpiryDate)
SELECT @ReceiptId, p.ProductId, 500, 350, p.Price * 0.6,
       CASE WHEN p.RowNum % 10 = 0 THEN DATEADD(day, 3, CAST(GETDATE() AS date))
            WHEN p.RowNum % 25 = 0 THEN DATEADD(day, -2, CAST(GETDATE() AS date))
            ELSE DATEADD(day, 90 + (p.RowNum % 60), CAST(GETDATE() AS date)) END
FROM @ProdIds p;

INSERT INTO dbo.StockBatches (StockReceiptId, ProductId, QuantityReceived, QuantityRemaining, UnitCost, ExpiryDate)
SELECT @ReceiptId, p.ProductId, 500, 480, p.Price * 0.58, NULL
FROM @ProdIds p;

/* 5. 4,000 synthetic sales across the last 30 days and 8,000 sale items */
;WITH N AS (
    SELECT TOP 4000 ROW_NUMBER() OVER (ORDER BY a.object_id, b.object_id) AS n
    FROM sys.all_objects a CROSS JOIN sys.all_objects b
)
INSERT INTO dbo.Sales (SoldByUserId, SaleDate, TotalAmount, IsCancelled)
SELECT CASE WHEN n % 3 = 0 THEN @AdminId ELSE @StaffId END,
       DATEADD(minute, -(n * 10), GETDATE()),
       500.00,
       CASE WHEN n % 50 = 0 THEN 1 ELSE 0 END
FROM N;

DECLARE @NewSales TABLE (RowNum int IDENTITY(1,1), SaleId int);
INSERT INTO @NewSales (SaleId)
SELECT TOP 4000 SaleId FROM dbo.Sales ORDER BY SaleId DESC;

INSERT INTO dbo.SaleItems (SaleId, ProductId, Quantity, UnitPrice)
SELECT s.SaleId, p.ProductId, 2, p.Price
FROM @NewSales s
JOIN @ProdIds p ON p.RowNum = ((s.RowNum - 1) % 200) + 1;

INSERT INTO dbo.SaleItems (SaleId, ProductId, Quantity, UnitPrice)
SELECT s.SaleId, p.ProductId, 1, p.Price
FROM @NewSales s
JOIN @ProdIds p ON p.RowNum = ((s.RowNum + 49) % 200) + 1;

/* Link SaleItemBatches so financial cost tracking has zero missing batch cost records */
INSERT INTO dbo.SaleItemBatches (SaleItemId, StockBatchId, QuantityUsed)
SELECT si.SaleItemId, b.StockBatchId, si.Quantity
FROM dbo.SaleItems si
CROSS APPLY (
    SELECT TOP 1 sb.StockBatchId
    FROM dbo.StockBatches sb
    WHERE sb.ProductId = si.ProductId
    ORDER BY sb.StockBatchId DESC
) b
WHERE si.SaleId IN (SELECT SaleId FROM @NewSales);

/* Keep Sales.TotalAmount accurate */
UPDATE s
SET TotalAmount = x.SumTotal
FROM dbo.Sales s
JOIN (
    SELECT SaleId, SUM(LineTotal) AS SumTotal
    FROM dbo.SaleItems
    GROUP BY SaleId
) x ON x.SaleId = s.SaleId
WHERE s.SaleId IN (SELECT SaleId FROM @NewSales);

COMMIT TRANSACTION;

SELECT
    (SELECT COUNT(*) FROM dbo.Products) AS Products,
    (SELECT COUNT(*) FROM dbo.StockBatches) AS StockBatches,
    (SELECT COUNT(*) FROM dbo.Sales) AS Sales,
    (SELECT COUNT(*) FROM dbo.SaleItems) AS SaleItems;
GO
