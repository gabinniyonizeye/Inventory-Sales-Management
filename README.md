# Inventory and Sales Management

This repository contains two separate projects:

- `InventorySalesManagement/`: the completed Razor Pages application.
- `InventorySalesManagement.Api/`: the team's Web API foundation and the new features members will build. See `InventorySalesManagement.Api/README.md` for its setup and collaboration instructions.

Both projects use the SQL scripts in `Database/InventorySalesDatabase/`. Keep local connection settings private. The instructions below describe the Razor project.

The Razor Pages project manages products, stock and sales and targets .NET 10. The Web API project is a separate starting point for the team's new implementation.

## Setup

1. Install the .NET 10 SDK, Visual Studio with ASP.NET and web development, SQL Server 2017 or newer, and SSMS.
2. Follow `Database/InventorySalesDatabase/README.md` to create a fresh local database and run the required scripts.
3. Copy `InventorySalesManagement/appsettings.Development.example.json` to `InventorySalesManagement/appsettings.Development.json`. Replace `YOUR_SQL_SERVER` with your own server name. Keep this local file and any passwords out of GitHub.
4. Open `InventorySalesManagement/InventorySalesManagement.slnx` in Visual Studio, restore packages, and run the project.

The database README includes development test accounts. They are shared test credentials and must not be used for real deployments. The app is still under development.

## Collaboration

Work on a feature branch and open a pull request when your work is ready. Include any stored procedure changes with your feature and tell the team which scripts to run. Pulling SQL scripts from GitHub does not automatically update a local database.
