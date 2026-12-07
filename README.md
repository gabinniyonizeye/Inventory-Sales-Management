# Inventory and Sales Management System

A web application for small and medium businesses to manage products, suppliers, incoming stock and sales. The system provides stock and expiry alerts, sales reports and a financial overview based on recorded sales and stock costs.

## Applications

- **Web API application:** `InventorySalesManagement.Api/` — ASP.NET Core Web API with an HTML, JavaScript and Bootstrap interface.
- **Razor Pages application:** `InventorySalesManagement/` — a separate ASP.NET Core Razor Pages application using the same database scripts.
- **Database scripts:** `Database/InventorySalesDatabase/` — SQL Server schema, stored procedures and development data.

## Features

- Sign in with administrator or sales staff accounts.
- Manage products, categories, suppliers and users according to role.
- Record stock receipts with multiple batches, purchase costs and optional expiry dates.
- View stock levels, low-stock alerts and expiry information.
- Record sales, track the batches used and review sales history and reports.
- Administrators can permanently delete products and their related history, delete unused categories, suppliers and accounts, and cancel eligible sales, receipts and stock batches.
- View a business dashboard with an administrator-only financial estimate.
- Ask the AI assistant questions using information available to the signed-in role.
- Choose a sales-report period and use the browser print dialog to save the report as a PDF.

The financial overview is an estimate based on recorded sales, sold stock costs and remaining stock that expired during the current month. It does not include rent, wages, taxes or other expenses and is not a full net-profit calculation.

## Tools and technologies

- C# and ASP.NET Core on .NET 10
- HTML, CSS, JavaScript and Bootstrap for the Web API interface
- SQL Server, SQL Server Management Studio (SSMS) and stored procedures
- Swagger for exploring and testing API endpoints
- Visual Studio with the ASP.NET and web development workload

## Set up the database

1. Install the .NET 10 SDK, Visual Studio, SQL Server or SQL Server LocalDB, and SSMS.
2. Open SSMS and connect to your SQL Server instance.
3. Follow [`Database/InventorySalesDatabase/README.md`](Database/InventorySalesDatabase/README.md) to create a fresh `InventorySalesDB` and run the scripts in the specified order, including the cancellation and product-deletion scripts. The optional sample-data script adds example records.
4. Each computer needs its own database setup. Cloning this repository downloads the SQL scripts but does not create or update the database automatically.

## Run the Web API application

1. Copy `InventorySalesManagement.Api/appsettings.Development.example.json` to `InventorySalesManagement.Api/appsettings.Development.json`.
2. Replace `YOUR_SQL_SERVER` in the copied file with your SQL Server instance. For LocalDB, a connection string can be:

   ```json
   "DefaultConnection": "Server=(localdb)\\MSSQLLocalDB;Database=InventorySalesDB;Trusted_Connection=True;TrustServerCertificate=True"
   ```

3. Open `InventorySalesManagement.Api/InventorySalesManagement.Api.slnx` in Visual Studio, restore packages and run the HTTPS profile.
4. Open the address displayed by Visual Studio for the application interface. Add `/swagger` to that address to explore the API while running in Development. Sign in to the application first for authenticated API requests in the same browser session.

Keep local configuration files and real connection secrets out of GitHub.

For an existing database, run `13_CancelTransactions.sql`, `14_CancelStockBatch.sql` and `15_ProductDeleteWithHistory.sql` in that order in SSMS before using the latest API. Cancelling an eligible sale restores its recorded stock allocations and removes it from sales totals. Receipts and individual batches can be cancelled only while their affected stock has not been used or changed. Each cancellation records its reason, time and administrator. Deleting a product permanently removes its stock batches and sale lines and changes historical totals; other products in mixed sales and receipts remain.

## AI assistant

The assistant is available to signed-in users and uses role-based access. With `Gemini:Enabled` set to `true` and an empty API key, it uses a local fallback. Setting `Gemini:Enabled` to `false` disables it. To use the optional Gemini provider, set the API key in local configuration or an environment variable, never in shared settings.

When Gemini is enabled with a key, the current question and selected role-filtered business context are sent to Google. Avoid entering passwords, API keys or personal information in questions. The assistant audit table records redacted interaction details; pattern-based redaction cannot guarantee that all sensitive information is removed. AI responses can be inaccurate, so check them against the application records. See [AI configuration](InventorySalesManagement.Api/AI_CONFIGURATION.md) for setup, data sharing and limitations.

## Run the Razor Pages application

Copy `InventorySalesManagement/appsettings.Development.example.json` to `InventorySalesManagement/appsettings.Development.json` and set your SQL Server instance. Open `InventorySalesManagement/InventorySalesManagement.slnx` in Visual Studio and run the application. It uses the same database setup described above.

## Development accounts

After running `05_TestUsers.sql` on a fresh database, use:

| Role | Username | Password |
| --- | --- | --- |
| Administrator | `admin` | `AdminTest!2026` |
| Sales staff | `sales` | `StaffTest!2026` |

These credentials are shared for local development and demonstrations only. Replace them before using the system with real business data.
