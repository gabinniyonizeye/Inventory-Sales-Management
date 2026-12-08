# Database setup

For a fresh development database, run these files in SSMS in this order: `01_CreateDatabase.sql`, `02_StoredProcedures.sql`, `05_TestUsers.sql`, then `07_UserProcedures.sql`, `08_Products_Categories_Procedures.sql`, `09_Suppliers_Stock_Procedures.sql`, `10_Sales_Dashboard_Reports.sql`, `10_AiAssistant_Audit_Table.sql`, `11_FinancialOverview.sql`, `12_SupplierSaveOutput.sql`, `13_CancelTransactions.sql`, `14_CancelStockBatch.sql`, `15_ProductDeleteWithHistory.sql`, `16_TotpMfa.sql`, `17_PerformanceOptimization.sql`, `18_EnterpriseMultiBranch.sql`, and optionally `03_SampleData.sql` once. Run 08 after 02 because it updates product and category procedures. The sample receipt uses the test administrator account. Do not run table creation against existing tables.

Users.UserId is an automatically generated integer. Receipts and sales reference Users. The two shared development accounts are admin / AdminTest!2026 and sales / StaffTest!2026. Their passwords are hashed and are public test credentials; do not use them in production. The application uses cookie login and administrator-only user management. Use ASP.NET Core PasswordHasher to verify the stored hashes.

CreatedAt uses the SQL Server local time. Keep local connection settings out of GitHub.




The financial overview estimates month-to-date sales less recorded batch costs and the purchase cost of remaining stock that expired in the month. It is not net profit and does not account for rent, wages, taxes or other expenses. Expiry values can change if stock records are corrected.

After script 11, run `12_SupplierSaveOutput.sql`. Existing databases must also run `10_AiAssistant_Audit_Table.sql` (to enable AI Assistant audit logging) and `12_SupplierSaveOutput.sql` (before using supplier creation or editing). Both scripts are safe to run on existing databases without recreating core tables.

Existing databases must also run `13_CancelTransactions.sql` followed by `14_CancelStockBatch.sql` before using cancellation. These add cancellation details and procedures without deleting existing records. Administrators can cancel a sale with a reason; the procedure restores its recorded batch allocations in a transaction. A stock receipt or individual batch can be cancelled only if the affected batches remain unused and unchanged. Cancelled batch quantities become zero. Cancellation preserves transaction history.

Run `15_ProductDeleteWithHistory.sql` after script 14 to enable administrator product deletion. Deleting a product permanently removes its batches and sale lines; mixed sales and receipts keep the other products, and sale totals are recalculated. Historical reports change as a result.

Run `16_TotpMfa.sql` after script 15 to add authenticator-based TOTP MFA columns (`TotpSecret`, `TotpEnabled`, `TotpEnrolledAt`, `LastTotpStep`) and MFA stored procedures on `dbo.Users`.

Run `17_PerformanceOptimization.sql` after script 16 to add the persisted `SaleDay` column, covering indexes on `Sales`, `SaleItems`, and `StockBatches`, and the bounded `dbo.usp_Sale_GetAll` history procedure.

Run `18_EnterpriseMultiBranch.sql` after script 17 to add global multi-branch & warehouse tables (`dbo.Branches`, `dbo.StockTransfers`, `dbo.StockTransferItems`), branch-scoped inventory/sales support, and atomic FEFO inter-branch transfers (`dbo.usp_TransferStock`).
