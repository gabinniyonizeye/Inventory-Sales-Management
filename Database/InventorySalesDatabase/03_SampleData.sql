USE InventorySalesDB;
GO
/* Run after scripts 01 through 17 on a fresh development database (or after clearing sample data).
   Realistic small-supermarket dataset using synthetic prices/contacts and complete FEFO batch allocations. */
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

IF EXISTS (SELECT 1 FROM dbo.Categories WHERE CategoryName = N'Dairy & Eggs')
    THROW 50100, 'Small-supermarket sample data appears to exist; this script must only be run once.', 1;
GO

DECLARE @adminId int = (SELECT UserId FROM dbo.Users WHERE UserName = N'admin');
DECLARE @salesId int = COALESCE((SELECT UserId FROM dbo.Users WHERE UserName = N'sales'), @adminId);
IF @adminId IS NULL THROW 50106, 'Run 05_TestUsers.sql before sample data.', 1;

BEGIN TRY
    BEGIN TRANSACTION;

    /* 1. Categories */
    INSERT INTO dbo.Categories (CategoryName, Description, IsActive) VALUES
    (N'Dairy & Eggs',        N'Fresh milk, yogurt, butter, and eggs',            1),
    (N'Beverages',           N'Drinking water, juices, coffee, and tea',         1),
    (N'Grains & Bakery',     N'Rice, flour, bread, and dry staples',             1),
    (N'Cooking Essentials',  N'Cooking oil, sugar, salt, and spices',            1),
    (N'Household & Cleaning',N'Detergents, dish soap, and home care supplies',   1);

    DECLARE @dairy     int = (SELECT CategoryId FROM dbo.Categories WHERE CategoryName = N'Dairy & Eggs'),
            @beverages int = (SELECT CategoryId FROM dbo.Categories WHERE CategoryName = N'Beverages'),
            @grains    int = (SELECT CategoryId FROM dbo.Categories WHERE CategoryName = N'Grains & Bakery'),
            @cooking   int = (SELECT CategoryId FROM dbo.Categories WHERE CategoryName = N'Cooking Essentials'),
            @household int = (SELECT CategoryId FROM dbo.Categories WHERE CategoryName = N'Household & Cleaning');

    /* 2. Products (12 everyday small-supermarket items; prices in RWF) */
    INSERT INTO dbo.Products (CategoryId, ProductName, SellingPrice, ReorderLevel, Unit, IsActive) VALUES
    (@dairy,     N'Inyange Fresh Milk 500ml',       1200.00, 10, N'pack',   1),
    (@dairy,     N'Plain Yogurt 400g',              1800.00,  6, N'cup',    1),
    (@dairy,     N'Farm Fresh Eggs (30 pcs)',       4500.00,  5, N'tray',   1),
    (@beverages, N'Mineral Water 500ml',             500.00, 24, N'bottle', 1),
    (@beverages, N'Rwanda Mountain Coffee 250g',    5500.00,  5, N'bag',    1),
    (@beverages, N'Mango Fruit Juice 1L',           2400.00,  8, N'carton', 1),
    (@grains,    N'Basmati Rice 5kg',              11500.00,  6, N'bag',    1),
    (@grains,    N'Azam Wheat Flour 2kg',           3800.00,  8, N'bag',    1),
    (@grains,    N'Sliced White Bread 400g',        1500.00,  5, N'loaf',   1),
    (@cooking,   N'Sunseed Cooking Oil 1L',         3600.00, 10, N'bottle', 1),
    (@cooking,   N'Brown Sugar 1kg',                2200.00, 10, N'bag',    1),
    (@household, N'Washing Powder 500g',            2000.00,  8, N'pack',   1);

    /* 3. Suppliers */
    INSERT INTO dbo.Suppliers (SupplierName, Phone, Email, Address, IsActive) VALUES
    (N'Kigali Dairy & Fresh Farms Ltd',   N'0788100201', N'orders@kigalidairy.example',   N'Nyabugogo Market Rd, Kigali', 1),
    (N'Rwanda Wholesale Foods Co.',       N'0788100202', N'supply@rwandafoods.example',   N'Gikondo Industrial Park',     1),
    (N'CleanHome & Beverage Distributors',N'0788100203', N'sales@cleanhome.example',      N'Remera Kisimenti, Kigali',    1);

    DECLARE @supDairy int = (SELECT SupplierId FROM dbo.Suppliers WHERE SupplierName = N'Kigali Dairy & Fresh Farms Ltd'),
            @supFoods int = (SELECT SupplierId FROM dbo.Suppliers WHERE SupplierName = N'Rwanda Wholesale Foods Co.'),
            @supClean int = (SELECT SupplierId FROM dbo.Suppliers WHERE SupplierName = N'CleanHome & Beverage Distributors');

    /* 4. Stock Receipts & Batches (include healthy, near-expiry, low-stock, and 1 small expired batch) */
    DECLARE @today date = CONVERT(date, GETDATE());

    INSERT INTO dbo.StockReceipts (SupplierId, ReceivedByUserId, ReceivedAt, Notes)
    VALUES (@supDairy, @adminId, DATEADD(day, -5, GETDATE()), N'Morning dairy and bakery delivery');
    DECLARE @rec1 int = SCOPE_IDENTITY();

    INSERT INTO dbo.StockBatches (StockReceiptId, ProductId, QuantityReceived, QuantityRemaining, UnitCost, ExpiryDate)
    SELECT @rec1, ProductId, 40, 40,  850.00, DATEADD(day, 4, @today)   FROM dbo.Products WHERE ProductName = N'Inyange Fresh Milk 500ml';
    INSERT INTO dbo.StockBatches (StockReceiptId, ProductId, QuantityReceived, QuantityRemaining, UnitCost, ExpiryDate)
    SELECT @rec1, ProductId, 20, 20, 1250.00, DATEADD(day, 14, @today)  FROM dbo.Products WHERE ProductName = N'Plain Yogurt 400g';
    -- Small older yogurt batch that expired 2 days ago to demonstrate expiry alerts & loss estimate
    INSERT INTO dbo.StockBatches (StockReceiptId, ProductId, QuantityReceived, QuantityRemaining, UnitCost, ExpiryDate)
    SELECT @rec1, ProductId,  2,  2, 1250.00, DATEADD(day, -2, @today)  FROM dbo.Products WHERE ProductName = N'Plain Yogurt 400g';
    INSERT INTO dbo.StockBatches (StockReceiptId, ProductId, QuantityReceived, QuantityRemaining, UnitCost, ExpiryDate)
    SELECT @rec1, ProductId, 18, 18, 3600.00, DATEADD(day, 12, @today)  FROM dbo.Products WHERE ProductName = N'Farm Fresh Eggs (30 pcs)';
    INSERT INTO dbo.StockBatches (StockReceiptId, ProductId, QuantityReceived, QuantityRemaining, UnitCost, ExpiryDate)
    SELECT @rec1, ProductId, 16, 16, 1050.00, DATEADD(day, 3, @today)   FROM dbo.Products WHERE ProductName = N'Sliced White Bread 400g';

    INSERT INTO dbo.StockReceipts (SupplierId, ReceivedByUserId, ReceivedAt, Notes)
    VALUES (@supFoods, @adminId, DATEADD(day, -4, GETDATE()), N'Dry grains and cooking staples restock');
    DECLARE @rec2 int = SCOPE_IDENTITY();

    INSERT INTO dbo.StockBatches (StockReceiptId, ProductId, QuantityReceived, QuantityRemaining, UnitCost, ExpiryDate)
    SELECT @rec2, ProductId, 15, 15, 8900.00, NULL                      FROM dbo.Products WHERE ProductName = N'Basmati Rice 5kg';
    INSERT INTO dbo.StockBatches (StockReceiptId, ProductId, QuantityReceived, QuantityRemaining, UnitCost, ExpiryDate)
    SELECT @rec2, ProductId, 25, 25, 2900.00, DATEADD(day, 120, @today) FROM dbo.Products WHERE ProductName = N'Azam Wheat Flour 2kg';
    INSERT INTO dbo.StockBatches (StockReceiptId, ProductId, QuantityReceived, QuantityRemaining, UnitCost, ExpiryDate)
    SELECT @rec2, ProductId, 30, 30, 2750.00, DATEADD(day, 180, @today) FROM dbo.Products WHERE ProductName = N'Sunseed Cooking Oil 1L';
    INSERT INTO dbo.StockBatches (StockReceiptId, ProductId, QuantityReceived, QuantityRemaining, UnitCost, ExpiryDate)
    SELECT @rec2, ProductId, 12, 12, 1650.00, NULL                      FROM dbo.Products WHERE ProductName = N'Brown Sugar 1kg';

    INSERT INTO dbo.StockReceipts (SupplierId, ReceivedByUserId, ReceivedAt, Notes)
    VALUES (@supClean, @adminId, DATEADD(day, -2, GETDATE()), N'Beverages and household goods delivery');
    DECLARE @rec3 int = SCOPE_IDENTITY();

    INSERT INTO dbo.StockBatches (StockReceiptId, ProductId, QuantityReceived, QuantityRemaining, UnitCost, ExpiryDate)
    SELECT @rec3, ProductId, 80, 80,  280.00, DATEADD(day, 240, @today) FROM dbo.Products WHERE ProductName = N'Mineral Water 500ml';
    INSERT INTO dbo.StockBatches (StockReceiptId, ProductId, QuantityReceived, QuantityRemaining, UnitCost, ExpiryDate)
    SELECT @rec3, ProductId, 12, 12, 3900.00, DATEADD(day, 180, @today) FROM dbo.Products WHERE ProductName = N'Rwanda Mountain Coffee 250g';
    INSERT INTO dbo.StockBatches (StockReceiptId, ProductId, QuantityReceived, QuantityRemaining, UnitCost, ExpiryDate)
    SELECT @rec3, ProductId, 10, 10, 1750.00, DATEADD(day, 45, @today)  FROM dbo.Products WHERE ProductName = N'Mango Fruit Juice 1L';
    INSERT INTO dbo.StockBatches (StockReceiptId, ProductId, QuantityReceived, QuantityRemaining, UnitCost, ExpiryDate)
    SELECT @rec3, ProductId, 24, 24, 1400.00, NULL                      FROM dbo.Products WHERE ProductName = N'Washing Powder 500g';

    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF XACT_STATE() <> 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
GO

/* 5. Record realistic supermarket sales via dbo.usp_CreateSale so every SaleItem has complete SaleItemBatches costs */
DECLARE @adminId int = (SELECT UserId FROM dbo.Users WHERE UserName = N'admin');
DECLARE @salesId int = COALESCE((SELECT UserId FROM dbo.Users WHERE UserName = N'sales'), @adminId);

DECLARE @pMilk   int = (SELECT ProductId FROM dbo.Products WHERE ProductName = N'Inyange Fresh Milk 500ml'),
        @pWater  int = (SELECT ProductId FROM dbo.Products WHERE ProductName = N'Mineral Water 500ml'),
        @pBread  int = (SELECT ProductId FROM dbo.Products WHERE ProductName = N'Sliced White Bread 400g'),
        @pEggs   int = (SELECT ProductId FROM dbo.Products WHERE ProductName = N'Farm Fresh Eggs (30 pcs)'),
        @pRice   int = (SELECT ProductId FROM dbo.Products WHERE ProductName = N'Basmati Rice 5kg'),
        @pOil    int = (SELECT ProductId FROM dbo.Products WHERE ProductName = N'Sunseed Cooking Oil 1L'),
        @pCoffee int = (SELECT ProductId FROM dbo.Products WHERE ProductName = N'Rwanda Mountain Coffee 250g'),
        @pSugar  int = (SELECT ProductId FROM dbo.Products WHERE ProductName = N'Brown Sugar 1kg'),
        @pSoap   int = (SELECT ProductId FROM dbo.Products WHERE ProductName = N'Washing Powder 500g'),
        @pJuice  int = (SELECT ProductId FROM dbo.Products WHERE ProductName = N'Mango Fruit Juice 1L');

DECLARE @outSaleId int;

-- Sale 1: Morning breakfast basket (leaves Sliced White Bread at low stock: 16 - 12 = 4 <= ReorderLevel 5)
DECLARE @s1 dbo.SaleItemList;
INSERT INTO @s1 (ProductId, Quantity) VALUES (@pMilk, 6), (@pBread, 12), (@pEggs, 3);
EXEC dbo.usp_CreateSale @SoldByUserId = @salesId, @Items = @s1, @SaleId = @outSaleId OUTPUT;

-- Sale 2: Family groceries basket (leaves Basmati Rice at low stock: 15 - 10 = 5 <= ReorderLevel 6)
DECLARE @s2 dbo.SaleItemList;
INSERT INTO @s2 (ProductId, Quantity) VALUES (@pRice, 10), (@pOil, 4), (@pSugar, 5);
EXEC dbo.usp_CreateSale @SoldByUserId = @salesId, @Items = @s2, @SaleId = @outSaleId OUTPUT;

-- Sale 3: Beverages & coffee checkout (leaves Mango Fruit Juice low: 10 - 4 = 6 <= ReorderLevel 8)
DECLARE @s3 dbo.SaleItemList;
INSERT INTO @s3 (ProductId, Quantity) VALUES (@pWater, 15), (@pCoffee, 2), (@pJuice, 4);
EXEC dbo.usp_CreateSale @SoldByUserId = @adminId, @Items = @s3, @SaleId = @outSaleId OUTPUT;

-- Sale 4: Household & kitchen top-up
DECLARE @s4 dbo.SaleItemList;
INSERT INTO @s4 (ProductId, Quantity) VALUES (@pSoap, 5), (@pMilk, 4), (@pWater, 10);
EXEC dbo.usp_CreateSale @SoldByUserId = @salesId, @Items = @s4, @SaleId = @outSaleId OUTPUT;
GO

/* Verify financial summary has zero missing batch cost records */
EXEC dbo.usp_Dashboard_FinancialSummary;
GO
