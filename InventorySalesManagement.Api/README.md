# Inventory and Sales Web API

The Web API application provides sign-in, user management, products and categories, suppliers, stock receipts, sales, alerts, dashboards and reports. The separate Razor Pages project remains in `../InventorySalesManagement`.

## Set up on your computer

1. Install the .NET 10 SDK, Visual Studio's ASP.NET workload, SQL Server and SSMS.
2. Use the scripts in `../Database/InventorySalesDatabase` in the order in its README to create your local database. Existing databases must run `10_AiAssistant_Audit_Table.sql` (AI audit logging) and `12_SupplierSaveOutput.sql`. Pulling code does not run SQL scripts. See `AI_CONFIGURATION.md` for optional Gemini API key configuration and AI data-sharing details.
3. Copy `appsettings.Development.example.json` to `appsettings.Development.json`. Replace `YOUR_SQL_SERVER` with your own SQL Server instance. This local file is ignored by Git; never commit real passwords or connection secrets.
4. Open `InventorySalesManagement.Api.slnx` in Visual Studio and run the HTTPS profile. Open the displayed address for the interface and add `/swagger` for Swagger.
5. Development accounts are `admin` / `AdminTest!2026` and `sales` / `StaffTest!2026`. These are shared examples for testing only, not real business passwords.

## First example

For a development example, sign in and use Swagger to request `GET /api/example/database`. `ExampleController` uses `Data/Database.cs` to open the connection and returns the database name as JSON. `GET /api/example/admin` demonstrates a server-side administrator role check. Swagger uses the same browser session after login.

## Team agreements

- Follow the database table names and relationships in the SQL scripts. Agree on endpoint names and request/response fields with the feature owners before building dependent screens; do not assume proposed names are already implemented.
- Both roles can view products and stock. Administrators manage products, categories, suppliers and incoming stock. Sales are available to both roles. Financial information is administrator-only.
- Near-expiry means within seven days; expired stock is not eligible for sale. Confirm transaction and batch allocation behavior in the shared SQL procedures.
- Work on a feature branch. Include your interface, API, relevant SQL, validation and testing together. Describe SQL setup and tests in the pull request. Do not modify the completed Razor project for this assignment.
- The leader will review each submission and track missing requirements or unverified tests as follow-up work.

## Using the application

Administrators manage users, products, suppliers and stock receipts. Both roles can view stock, record sales and open reports. The dashboard refreshes alerts while it is open; near-expiry means seven days. Financial estimates are administrator-only and exclude expenses that the system does not record.

The six large root-level completion and reference documents are historical submission notes; their statements about branches, endpoints and completion may be outdated. This README and the database setup README describe the current project.
