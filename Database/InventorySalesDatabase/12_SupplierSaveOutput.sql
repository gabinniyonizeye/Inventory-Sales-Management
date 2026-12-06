USE InventorySalesDB;
GO
-- Add an optional output parameter while keeping existing callers compatible.
CREATE OR ALTER PROCEDURE dbo.Supplier_Save
 @SupplierId int=NULL, @SupplierName nvarchar(150), @Phone nvarchar(30)=NULL,
 @Email nvarchar(150)=NULL, @Address nvarchar(250)=NULL, @IsActive bit=1,
 @NewSupplierId int=NULL OUTPUT
AS
BEGIN
 SET NOCOUNT ON;
 SET @SupplierName=TRIM(@SupplierName); SET @Phone=NULLIF(TRIM(@Phone),N'');
 SET @Email=NULLIF(TRIM(@Email),N''); SET @Address=NULLIF(TRIM(@Address),N'');
 IF NULLIF(@SupplierName,N'') IS NULL THROW 50003,'Supplier name is required.',1;
 IF @SupplierId IS NULL
 BEGIN
  INSERT dbo.Suppliers(SupplierName,Phone,Email,Address,IsActive) VALUES(@SupplierName,@Phone,@Email,@Address,@IsActive);
  SET @NewSupplierId=CONVERT(int,SCOPE_IDENTITY());
 END
 ELSE
 BEGIN
  IF NOT EXISTS(SELECT 1 FROM dbo.Suppliers WHERE SupplierId=@SupplierId) THROW 50012,'Supplier was not found.',1;
  UPDATE dbo.Suppliers SET SupplierName=@SupplierName,Phone=@Phone,Email=@Email,Address=@Address,IsActive=@IsActive WHERE SupplierId=@SupplierId;
  SET @NewSupplierId=@SupplierId;
 END
END;
GO
