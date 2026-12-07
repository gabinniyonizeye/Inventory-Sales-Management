# Technical Report — Inventory & Sales Management Web API

**Course:** INSY 8411 — .NET Development  
**Project:** Inventory & Sales Management System (`InventorySalesManagement.Api`)  
**Repository:** https://github.com/gabinniyonizeye/Inventory-Sales-Management  

---

## 1. Problem Scope & Domain Rules

Small and medium retail businesses need an accurate way to manage products, suppliers, incoming stock batches, and point-of-sale transactions without overselling or selling expired stock.

The application implements end-to-end workflows backed by SQL Server stored procedures:
1. **Product, Category & Supplier Administration** (`Administrator` only for mutations; read access for authenticated users, with supplier contact details protected).
2. **Stock Receiving with Batch Tracking** (`Administrator` only): records `StockReceipts` and `StockBatches` with unit purchase cost and optional expiry dates.
3. **Point-of-Sale Workflow (`POST /api/sales`)** (`Administrator` and `Sales Staff`):
   - Validates product existence, active status, and non-expired available quantity.
   - Deducts stock atomically inside a serialized SQL transaction (`sys.sp_getapplock` + `UPDLOCK, HOLDLOCK`) using **FEFO (First-Expired, First-Out)** allocation (`SaleItemBatches`), with non-expiring batches consumed last and expired batches excluded.
   - Rejects insufficient or expired stock with a controlled `400 Bad Request` domain error (`THROW 50001`).
4. **Transaction Cancellation & Safe Deletion** (`Administrator` only): restores allocated batch quantities on sale cancellation (`dbo.usp_CancelSale`), blocks cancelling receipts/batches whose stock was already sold, and safely deletes products with history (`dbo.Product_DeleteWithHistory`).
5. **Dashboards, Alerts, Reports & Role-Filtered AI Assistant**: 7-day near-expiry alerts, sales/inventory reports, administrator-only financial estimates, and a 5-layer security-filtered AI assistant (`dbo.AiAssistantAudit`).

---

## 2. Architecture & Data Model

### 2.1 High-Level Architecture

* **Frontend (`InventorySalesManagement.Api/wwwroot/`)**: Vanilla HTML, Bootstrap 5, and modular JavaScript calling REST endpoints over `fetch` using `HttpOnly`, `SameSite=Strict` session cookies. The browser never connects to SQL Server directly.
* **API Layer (`InventorySalesManagement.Api/Controllers/`)**: ASP.NET Core (.NET 10) REST controllers (`AuthController`, `SalesController`, `ProductsController`, `CategoriesController`, `SuppliersController`, `ReceiptsController`, `BatchesController`, `UsersController`, `OverviewController`, `AiAssistantController`, `VersionController`).
* **Security & Services (`Security/`, `Services/`)**:
  * `TotpService` (RFC 6238 HMAC-SHA1 TOTP, 30s step, Base32 secrets, `QRCoder` SVG QR generation, replay prevention via `LastTotpStep`).
  * `MfaChallengeService` (HMAC-SHA256 signed, 5-minute, single-use challenge tokens tracked in `IMemoryCache`).
  * `RateLimitService` (sliding-window rate limiting for login, MFA verification, and AI queries).
  * `DataCacheService` (read-through `IMemoryCache` with atomic `CancellationChangeToken` invalidation on every write).
* **Persistence (`Database/InventorySalesDatabase/`)**: SQL Server 2022 / LocalDB database `InventorySalesDB` accessed via `Microsoft.Data.SqlClient` stored procedures and parameterized queries (`01` through `17`).

### 2.2 Core Relational Data Model

| Table | Purpose | Key Constraints / Relationships |
| --- | --- | --- |
| `dbo.Users` | Accounts, roles (`Administrator`, `Sales Staff`), PBKDF2 `PasswordHash`, TOTP MFA state (`TotpSecret`, `TotpEnabled`, `LastTotpStep`) | `UserName` unique; role `CHECK` constraint |
| `dbo.Categories` | Product groupings | `CategoryName` unique |
| `dbo.Products` | Catalog items, `SellingPrice`, `ReorderLevel`, `Unit` | `FK -> Categories` |
| `dbo.Suppliers` | Supplier directory & contact info | Admin-restricted contact fields |
| `dbo.StockReceipts` | Incoming stock headers + cancellation metadata | `FK -> Suppliers`, `FK -> Users` |
| `dbo.StockBatches` | Batch quantities (`QuantityReceived`, `QuantityRemaining`), `UnitCost`, `ExpiryDate` | `CK (QuantityRemaining BETWEEN 0 AND QuantityReceived)` |
| `dbo.Sales` | Sale headers, `TotalAmount`, persisted `SaleDay`, cancellation metadata | `FK -> Users` |
| `dbo.SaleItems` | Sale line items + persisted `LineTotal` | `FK -> Sales`, `FK -> Products` |
| `dbo.SaleItemBatches` | Batch-level FEFO deduction audit trail | `FK -> SaleItems`, `FK -> StockBatches` |
| `dbo.AiAssistantAudit` | Redacted AI query/response & security-alert log | Pattern-based PII/secret redaction |

---

## 3. Security Risks & Controls Mapping

| Risk | Control Implemented | Code / Verification Evidence |
| --- | --- | --- |
| **Credential-only compromise (missing 2nd factor)** | Mandatory RFC 6238 TOTP MFA. Password-only login clears any existing cookie and issues a short-lived challenge token; protected endpoints return `401` until `POST /api/auth/mfa/verify` or `/enroll-verify` succeeds. TOTP code replay within the same 30s step is blocked via `LastTotpStep`. | `AuthController.cs`, `TotpService.cs`, `MfaChallengeService.cs`, `16_TotpMfa.sql`; verified by `MfaEnforcement_PasswordAloneCannotAccessProtectedApi_TotpSucceeds` |
| **Privilege escalation / broken access control** | Server-side `[Authorize]` + `[Authorize(Roles = "Administrator")]` on admin-only routes (`/api/users`, `/api/suppliers`, `/api/receipts`, `/api/overview/financial`, product/category writes, cancellations). Cookie `OnValidatePrincipal` verifies `IsActive` & `Role` and is immediately invalidated on user updates/deletes. | `Program.cs`, `UsersController.cs`, `OverviewController.cs`; verified by `Authorization_AdminSucceedsAndSalesStaffIsDeniedOnRestrictedEndpoints` and `DeactivatingUser_ImmediatelyInvalidatesCachedSession` |
| **SQL injection & malformed input** | Parameterized stored procedures, DataAnnotations validation, explicit bounds checks, and `SqlException` handling returning controlled JSON messages without stack traces. | `SalesController.cs`, `ReceiptsController.cs`, `ProductsController.cs`, `CategoriesController.cs`, `OverviewController.cs` |
| **Frontend session exposure / UI-only enforcement bypass** | `POST /api/auth/logout` clears `HttpOnly`, `SameSite=Strict` cookie and resets client timers/cached user promises (`navigation.js`, `app.js`). Server enforces all permissions even when API is called directly. | `navigation.js`, `app.js`; tested directly via `HttpClient` in `ApiWorkflowAndSecurityTests.cs` |
| **Secrets in source control & sensitive data in logs** | `appsettings.Development.json` is gitignored; `MfaChallengeService` uses configured secret or per-process CSPRNG key; `AiSecurityPolicy.SanitizeForLogging` redacts keys/passwords/PII; auth/error logs record `UserId` without passwords or tokens. | `.gitignore`, `appsettings.Development.example.json`, `AiSecurityPolicy.cs`, `AuthController.cs` |
| **Brute-force / payload abuse** | Sliding-window rate limits on `POST /api/auth/login` (10 req/min -> `429`), `/api/auth/mfa/*` (5 req/5 min -> `429`), and `/api/aiassistant/query`; request item caps (`<= 100` lines). | `RateLimitService.cs`, `AuthController.cs`, `SalesController.cs`; verified by `AbuseProtection_EnforcesLoginRateLimitAndBoundedSalePayload` |

---

## 4. Performance Evidence, Optimizations & Analysis

### 4.1 Environment & Benchmark Workload

* **Host:** Windows 11 (`Microsoft Windows NT 10.0.26300.0`), .NET `10.0.15`, 16 logical cores, Release build (`InventorySalesManagement.Api.exe`), SQL Server LocalDB (`(localdb)\MSSQLLocalDB`).
* **Synthetic Dataset (`perf/seed_benchmark_data.sql`):** `203` products, `403` stock batches, `4,002` sales, `8,002` sale items.
* **API Load Test (`perf/load_test.ps1`):** `20` concurrent workers, `15s` measured run after `3s` warmup. Request mix: `35%` `/api/overview/dashboard`, `25%` `/api/sales`, `25%` `/api/products`, `15%` `/api/overview/sales-report`.
* **Browser Baseline (`perf/browser_perf.ps1`):** Headless Chromium/Chrome via Chrome DevTools Protocol (CDP) loading `/` as an authenticated Administrator across 1 cold + 2 warm runs.

### 4.2 Reproducing the Benchmarks

```powershell
# 1. Seed synthetic workload data
sqlcmd -S "(localdb)\MSSQLLocalDB" -i "perf/seed_benchmark_data.sql"

# 2. Start Release API on http://127.0.0.1:5165, then run:
./perf/load_test.ps1 -BaseUrl "http://127.0.0.1:5165" -Concurrency 20 -DurationSeconds 15 -OutFile "perf/results/after_api.json"
./perf/browser_perf.ps1 -BaseUrl "http://127.0.0.1:5165" -OutFile "perf/results/after_browser.json" -Runs 3
```

Raw result files are saved in:
* `perf/results/before_api.json` & `perf/results/after_api.json`
* `perf/results/before_browser.json` & `perf/results/after_browser.json`

### 4.3 Identified Bottlenecks & Targeted Fixes

1. **Per-request DB Auth Round-Trip & Unbounded SQL/Serialization Overhead (API):**
   * *Evidence:* Before optimization, `GET /api/overview/sales-report` hit `p95 = 249.23 ms` and `GET /api/sales` hit `p95 = 157.63 ms` (overall `334.70 req/s`, `p95 = 179.14 ms`).
   * *Root Causes:*
     1. `OnValidatePrincipal` opened a SQL connection to run `dbo.User_GetById` on every authenticated request.
     2. `dbo.usp_Sale_GetAll` executed 2 correlated scalar subqueries per row (`4,002 × 2 = 8,004` subqueries) and returned all `4,002` rows when unfiltered.
     3. `dbo.Sales` lacked covering indexes on `(IsCancelled, SaleDate)` and `(IsCancelled, SaleDay)`, and `OverviewController` / `SalesController` used synchronous SQL I/O.
     4. Read-heavy dashboard/report/catalog endpoints recalculated identical aggregates on every concurrent poll.
   * *Fixes Applied:*
     * `Database/InventorySalesDatabase/17_PerformanceOptimization.sql`: Added persisted `SaleDay` column, covering indexes (`IX_Sales_IsCancelled_SaleDate`, `IX_Sales_IsCancelled_SaleDay`, `IX_SaleItems_SaleId`, `IX_StockBatches_ProductId_Remaining_Expiry`), and bounded unfiltered `usp_Sale_GetAll` to recent `@Limit = 200` rows.
     * `Program.cs` & `UsersController.cs`: Added 15s `IMemoryCache` for `OnValidatePrincipal` with **immediate cache eviction** on user update, MFA reset, or deletion.
     * `Services/DataCacheService.cs` + `OverviewController.cs` + `ProductsController.cs`: Converted hot paths to `async`/`await` + added `10s` read cache with atomic `CancellationChangeToken` invalidation on every write (`SalesController`, `ReceiptsController`, `BatchesController`, `ProductsController`), plus `Fastest` response compression.

2. **Duplicate API Calls & Uncached Vendor Assets on Dashboard Load (Frontend):**
   * *Evidence:* Headless Chrome CDP baseline (`before_browser.json`) showed **3 separate `/api/auth/me` calls** (`navigation.js`, `app.js`, `assistant-widget.js`) and **3 separate `/api/overview/dashboard` calls** on a single page load of `/`, transferring `421,606 B` on every warm reload because `Program.cs` disabled caching on `/lib/*`.
   * *Fixes Applied:*
     * Shared `window.getCurrentUserOnce()` across `navigation.js`, `app.js`, and `assistant-widget.js` (cleared on sign-out/sign-in).
     * Updated `overview.js` to pass alert counts directly to `window.setNavigationAlertCount()` and run `/api/overview/financial` in parallel with `dashboard`, `sales-report`, and `inventory-report`.
     * Enabled 7-day caching (`public, max-age=604800`) on immutable `/lib/*` assets while keeping application HTML/JS/CSS fresh (`no-cache`).

### 4.4 Before vs. After Comparison

#### API Load Test (`Concurrency = 20`, `Duration = 15s`, `0%` Errors in Both Runs)

| Endpoint / Metric | Before RPS | After RPS | Before p95 (ms) | After p95 (ms) | p95 Improvement |
| --- | ---: | ---: | ---: | ---: | ---: |
| **Overall Mixed Workload** | **334.70** | **3,462.90** | **179.14** | **26.05** | **-85.5%** |
| `/api/overview/dashboard` (35%) | 117.48 | 1,213.76 | 31.99 | 1.29 | -96.0% |
| `/api/overview/sales-report` (15%) | 50.24 | 519.33 | 249.23 | 2.10 | -99.2% |
| `/api/products` (25%) | 83.63 | 864.48 | 49.24 | 2.18 | -95.6% |
| `/api/sales` (25%, uncached SQL) | 83.36 | 865.34 | 157.63 | 37.26 | -76.4% |

*Error rate remained `0.00%` across all `5,023` before requests and `52,031` after requests. All 10 automated functional and security tests pass after optimization.*

#### Browser Page Load on `/` (Headless Chrome CDP)

| Metric | Before | After | Improvement |
| --- | ---: | ---: | ---: |
| `/api/auth/me` requests per load | 3 | 1 | -66.7% |
| `/api/overview/dashboard` requests per load | 3 | 1 | -66.7% |
| Network requests (cold / warm) | 18 / 17 | 14 / 13 | -4 requests |
| Transferred bytes (cold) | 421,705 B | 104,492 B | -75.2% |
| Transferred bytes (warm run 2–3) | 421,606 B | 23,836 B | -94.3% |
| Dashboard ready (cold) | 411.11 ms | 289.02 ms | -29.7% |
| Dashboard ready (warm run 3) | 234.57 ms | 157.02 ms | -33.1% |

### 4.5 Limitations & Trade-Offs

* **Short-Lived Validation Cache (15s):** Although admin actions via `UsersController` invalidate the cache immediately, direct out-of-band SQL edits to `dbo.Users.IsActive` take up to 15s to reflect.
* **Single-Node `IMemoryCache`:** `DataCacheService` invalidation works cleanly on a single web instance; horizontal scaling to multiple instances would require Redis or distributed cache pub/sub invalidation.
* **Unfiltered Sales History Cap (`TOP 200`):** `GET /api/sales` without date parameters returns the latest 200 sales for responsiveness; date-range filters (`?from=...&to=...`) remain available for older audits.

---

## 5. CI/CD & Deployment Verification

* **Pipeline (`.github/workflows/ci-cd.yml`):** Automatically provisions SQL Server 2022 in GitHub Actions, executes `01`–`17` SQL scripts via `ci/DbInit`, builds `InventorySalesManagement.Api.slnx`, runs all xUnit tests, publishes the Docker container (`Dockerfile`), and verifies `/api/version` (`commitSha`).
