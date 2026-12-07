# Team Contribution Summary

**Repository:** https://github.com/gabinniyonizeye/Inventory-Sales-Management  
**Target Submission Project:** `InventorySalesManagement.Api/` and `Database/InventorySalesDatabase/`

---

## Team Members & Module Ownership

### 1. Gabin NIYONIZEYE — Team Lead, Architecture, Security, Core Modules, Performance & CI/CD
* **Primary Responsibilities:**
  * Initial database schema (`01_CreateDatabase.sql`, `02_StoredProcedures.sql`, `05_TestUsers.sql`) and shared Web API foundation (`6811b05`, `c1a6ca6`).
  * Cookie authentication & `OnValidatePrincipal` DB verification, Administrator user management (`be70551`), role-based financial overview (`40b46cb`, `11_FinancialOverview.sql`), business dashboards & printable reports (`1e17f87`, `de44239`, `66d03db`).
  * Safe deletion and transaction cancellations (`714547a`, `05a1053`, `13_CancelTransactions.sql`, `14_CancelStockBatch.sql`, `15_ProductDeleteWithHistory.sql`).
  * Cross-module integration & PR reviews (`e17c4f0`, `dbc65c9`, `0570683`, `8c4153b`, `453611c`, `18f2361`).
  * Exam readiness hardening: RFC 6238 TOTP MFA (`16_TotpMfa.sql`, `TotpService.cs`, `MfaChallengeService.cs`), login/MFA rate limiting, `xUnit` integration & security tests (`InventorySalesManagement.Api.Tests/`), performance benchmarking & SQL/API/frontend optimizations (`17_PerformanceOptimization.sql`, `DataCacheService.cs`, `perf/`), CI/CD & Docker (`.github/workflows/ci-cd.yml`, `Dockerfile`, `ci/DbInit/`), and technical documentation (`docs/TECHNICAL_REPORT.md`, `README.md`).

### 2. NKURUNZIZA Salomon — Suppliers, Stock Receiving & Secure AI Assistant
* **Primary Responsibilities:**
  * Suppliers & Stock Receiving API endpoints, models, and stored procedures (`d17adc4`, `cb4dbc6`, PR `#5` `9dbf9d0`, `09_Suppliers_Stock_Procedures.sql`).
  * 5-layer security-hardened AI Assistant (`AiAssistantController.cs`, `AiSecurityPolicy.cs`, `AiContextBuilder.cs`, `AiAuditLogger.cs`, `AiOrchestrator.cs`, `GeminiAiService.cs`, `RateLimitService.cs`, `10_AiAssistant_Audit_Table.sql`, floating chat UI) (`940dcef`, `6a36d22`, `62afa62`, `bcb8906`).
  * Testing & setup guides (`169b9b1`, `71b7c1b`, `c6e828a`, `4f73d50`, `AI_CONFIGURATION.md`).

### 3. MUYOBOKE Emmanuel — Products, Categories & PR Reviews
* **Primary Responsibilities:**
  * Products and Categories Web API controllers, models, and stored procedures (`3007065`, `c250e75`, `08_Products_Categories_Procedures.sql`).
  * Pull request reviews & merges (`9dbf9d0` PR `#5`, `a118319` PR `#6`).

### 4. Nadjilem Nayam Oscar — Sales Transactions, Dashboard Alerts & Reports
* **Primary Responsibilities:**
  * Sales creation (`dbo.usp_CreateSale` FEFO batch deduction), sales history & details API and screens (`c04190c`, `41074db`, `sales.js`, `sales-history.js`, `sale-details.js`).
  * Dashboard alerts and sales/inventory reporting stored procedures (`10_Sales_Dashboard_Reports.sql`) and UI (`9c33d58`, `962483b` PR `#3`).

---

## Shared & Collaborative Work

* **Shared Database (`Database/InventorySalesDatabase/`):** All members contributed numbered SQL scripts in sequential order (`01` through `17`) so the entire application initializes deterministically in SSMS and CI/CD.
* **Cross-Module Integration & Security Reviews:** Navigation shell, role guards, error handling consistency, and AI security boundary hardening (`PR #6` & `PR #7` reviews) were verified collaboratively across `Sales Staff` and `Administrator` accounts.
