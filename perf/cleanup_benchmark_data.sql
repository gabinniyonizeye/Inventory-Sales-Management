/* perf/cleanup_benchmark_data.sql
   Removes the synthetic benchmark dataset and perf_bench_admin account
   if you want to restore a small clean database after benchmarking. */
USE InventorySalesDB;
GO
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO
SET NOCOUNT ON;
SET XACT_ABORT ON;

BEGIN TRANSACTION;

DELETE sib
FROM dbo.SaleItemBatches sib
JOIN dbo.SaleItems si ON si.SaleItemId = sib.SaleItemId
JOIN dbo.Products p ON p.ProductId = si.ProductId
WHERE p.ProductName LIKE N'Bench Product %';

DELETE si
FROM dbo.SaleItems si
JOIN dbo.Products p ON p.ProductId = si.ProductId
WHERE p.ProductName LIKE N'Bench Product %';

DELETE s
FROM dbo.Sales s
WHERE NOT EXISTS (SELECT 1 FROM dbo.SaleItems si WHERE si.SaleId = s.SaleId)
  AND s.SaleId > 2;

DELETE sb
FROM dbo.StockBatches sb
JOIN dbo.Products p ON p.ProductId = sb.ProductId
WHERE p.ProductName LIKE N'Bench Product %';

DELETE FROM dbo.StockReceipts WHERE Notes = N'Benchmark receipt';
DELETE FROM dbo.Products WHERE ProductName LIKE N'Bench Product %';
DELETE FROM dbo.Suppliers WHERE SupplierName LIKE N'Bench Supplier %';
DELETE FROM dbo.Categories WHERE CategoryName LIKE N'Bench Category %';
DELETE FROM dbo.Users WHERE UserName = N'perf_bench_admin';

COMMIT TRANSACTION;
GO
