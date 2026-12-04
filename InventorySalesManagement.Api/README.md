# Group Web API foundation

This is the shared starting point for the team's Web API. The completed Razor Pages project remains in `../InventorySalesManagement`. Feature screens and APIs for products, suppliers, stock, sales, dashboards and reports are for the assigned members to build.

## Set up on your computer

1. Install the .NET 10 SDK, Visual Studio's ASP.NET workload, SQL Server and SSMS.
2. Use the scripts in `../Database/InventorySalesDatabase` in the order in its README to create your local database. The repository already contains SQL procedures from the Razor project; review and reuse or update the relevant ones as needed for your feature. Pulling code does not run SQL scripts.
3. Copy `appsettings.Development.example.json` to `appsettings.Development.json`. Replace `YOUR_SQL_SERVER` with your own SQL Server instance. This local file is ignored by Git; never commit real passwords or connection secrets.
4. Open `InventorySalesManagement.Api.slnx` in Visual Studio and run the HTTPS profile. Open the displayed address for the interface and add `/swagger` for Swagger.
5. Development accounts are `admin` / `AdminTest!2026` and `sales` / `StaffTest!2026`. These are shared examples for testing only, not real business passwords.

## First example

Sign in and select **Check database connection**. The button in `wwwroot/js/app.js` requests `GET /api/example/database`. `ExampleController` uses `Data/Database.cs` to open the connection and returns the database name as JSON. `GET /api/example/admin` demonstrates a server-side administrator role check. Swagger uses the same browser session after login.

## Team agreements

- Follow the database table names and relationships in the SQL scripts. Agree on endpoint names and request/response fields with the feature owners before building dependent screens; do not assume proposed names are already implemented.
- Both roles can view products and stock. Administrators manage products, categories, suppliers and incoming stock. Sales are available to both roles. Financial information is administrator-only.
- Near-expiry means within seven days; expired stock is not eligible for sale. Confirm transaction and batch allocation behavior in the shared SQL procedures.
- Work on a feature branch. Include your interface, API, relevant SQL, validation and testing together. Describe SQL setup and tests in the pull request. Do not modify the completed Razor project for this assignment.
- The leader will review each submission and track missing requirements or unverified tests as follow-up work.
