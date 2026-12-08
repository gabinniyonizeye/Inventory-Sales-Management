# Inventory and Sales Management System

A global-ready enterprise web application for multi-branch retail stores and warehouses to manage products, suppliers, incoming stock batches, atomic FEFO inter-branch transfers, and point-of-sale transactions with role-based access control, mandatory authenticator-based MFA (TOTP), Dark/Light theme, multi-language support (**English, Français, Kinyarwanda**), stock/expiry alerts, sales reports, and an administrator-only financial overview.

## Applications

* **Web API application (Exam Submission Target):** `InventorySalesManagement.Api/` — ASP.NET Core 10 Web API with an HTML, JavaScript, and Bootstrap 5 interface in `wwwroot/`.
* **Automated tests:** `InventorySalesManagement.Api.Tests/` — xUnit unit and `WebApplicationFactory` integration tests covering end-to-end workflows, domain failures, TOTP MFA enforcement, RBAC authorization, and rate limiting.
* **Database scripts:** `Database/InventorySalesDatabase/` — SQL Server schema, stored procedures, TOTP MFA migration (`16_TotpMfa.sql`), performance indexes (`17_PerformanceOptimization.sql`), and synthetic sample data.
* **Performance & CI/CD:** `perf/` (load test + headless browser probes and saved `before`/`after` results), `ci/DbInit/` (automated schema initializer), `Dockerfile`, and `.github/workflows/ci-cd.yml`.
* **Documentation & Reports:** [`docs/TECHNICAL_REPORT.md`](docs/TECHNICAL_REPORT.md), [`docs/CONTRIBUTION_SUMMARY.md`](docs/CONTRIBUTION_SUMMARY.md), and [`docs/openapi.json`](docs/openapi.json).
* *(Legacy reference)* `InventorySalesManagement/` — separate Razor Pages project sharing the SQL scripts.

---

## Prerequisites

* [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
* SQL Server 2022 or SQL Server LocalDB (`(localdb)\MSSQLLocalDB`)
* Optional: SSMS, Docker, Google Chrome / Microsoft Edge (for browser performance probe)

---

## Database Setup

1. Follow [`Database/InventorySalesDatabase/README.md`](Database/InventorySalesDatabase/README.md) in SSMS to run scripts **`01` through `17`** in order (`01_CreateDatabase.sql` → `17_PerformanceOptimization.sql`), then `03_SampleData.sql` once.
2. Or initialize a fresh SQL Server instance automatically with the included `DbInit` tool:

```powershell
dotnet run --project ci/DbInit/DbInit.csproj -- "Server=(localdb)\MSSQLLocalDB;Database=master;Trusted_Connection=True;TrustServerCertificate=True;" "Database/InventorySalesDatabase"
```

---

## Safe Configuration & Secrets

Never commit real connection strings, API keys, or signing keys to Git (`appsettings.Development.json` is gitignored).

1. Copy `InventorySalesManagement.Api/appsettings.Development.example.json` to `InventorySalesManagement.Api/appsettings.Development.json` and set your SQL Server instance (for LocalDB):

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=(localdb)\\MSSQLLocalDB;Database=InventorySalesDB;Trusted_Connection=True;TrustServerCertificate=True"
  }
}
```

2. Optionally store secrets via **.NET User Secrets** or environment variables:

```powershell
dotnet user-secrets set "Security:MfaChallengeKey" "replace-with-32-char-random-secret" --project InventorySalesManagement.Api/InventorySalesManagement.Api.csproj
dotnet user-secrets set "Gemini:ApiKey" "optional-gemini-key" --project InventorySalesManagement.Api/InventorySalesManagement.Api.csproj
```

If `Security:MfaChallengeKey` is omitted locally, `MfaChallengeService` generates an ephemeral per-process CSPRNG key automatically.

---

## Startup & Automated Test Commands

### Run the Web API

```powershell
dotnet run --project InventorySalesManagement.Api/InventorySalesManagement.Api.csproj
```

* Open the displayed HTTPS/HTTP URL (e.g. `https://localhost:7161` or `http://localhost:5161`).
* Swagger UI is available at `/swagger` (and OpenAPI spec at `/swagger/v1/swagger.json` or [`docs/openapi.json`](docs/openapi.json)).

### Run Automated Tests

Ensure `InventorySalesDB` is created and `appsettings.Development.json` (or `ConnectionStrings__DefaultConnection`) points to SQL Server, then run:

```powershell
dotnet test InventorySalesManagement.Api/InventorySalesManagement.Api.slnx --verbosity normal
```

The suite (`10` tests) verifies:
* TOTP generation, RFC 6238 verification, and same-window code replay rejection.
* Password-only login cannot access protected APIs (`401`), while valid TOTP enrollment/verification succeeds (`200`).
* Role authorization (`Administrator` succeeds vs `Sales Staff` gets `403` on admin endpoints) and immediate session revocation on user deactivation.
* Full end-to-end sale workflow (create category, product, supplier, receipt, sale, batch deduction, sale cancellation) + domain-rule failure (`400` on insufficient stock).
* Login brute-force rate limiting (`429 Too Many Requests`) and bounded payload checks.

---

## Authenticator-Based MFA & Demo Accounts

After running `05_TestUsers.sql` and `16_TotpMfa.sql`, two synthetic demo accounts are available:

| Role | Username | Password | MFA (TOTP) |
| --- | --- | --- | --- |
| Administrator | `admin` | `AdminTest!2026` | Enrolled on first sign-in via authenticator app |
| Sales Staff | `sales` | `StaffTest!2026` | Enrolled on first sign-in via authenticator app |

1. Enter username and password on `/` and click **Continue**.
2. On first sign-in (or after an administrator clicks **Reset MFA** on `/users.html`), scan the displayed QR code (or copy the setup key) into **Google Authenticator**, **Microsoft Authenticator**, or **Authy**, then submit the 6-digit code.
3. On subsequent sign-ins, enter your username/password followed by the current 6-digit code from your authenticator app.

---

## OpenAPI Description & Main Workflow Examples

* **OpenAPI JSON:** [`docs/openapi.json`](docs/openapi.json) (live at `/swagger/v1/swagger.json` when Swagger is enabled).
* **Swagger UI:** `/swagger`

### Example `curl` Workflow (Windows / Linux)

```bash
BASE="http://localhost:5161"

# 1. Verify password alone cannot access protected endpoints
curl -i "$BASE/api/products"
# -> HTTP/1.1 401 Unauthorized

# 2. Step 1 login (returns challengeToken + QR/manual key if first login, no auth cookie yet)
curl -s -X POST "$BASE/api/auth/login" \
  -H "Content-Type: application/json" \
  -d '{"userName":"sales","password":"StaffTest!2026"}'

# 3. Step 2 MFA verification (use /api/auth/mfa/enroll-verify on first login, /api/auth/mfa/verify afterwards)
curl -i -c cookies.txt -X POST "$BASE/api/auth/mfa/verify" \
  -H "Content-Type: application/json" \
  -d '{"challengeToken":"<CHALLENGE_TOKEN>","code":"<6_DIGIT_TOTP>"}'
# -> HTTP/1.1 200 OK (sets HttpOnly InventoryGroup.Session cookie)

# 4. List sellable products
curl -s -b cookies.txt "$BASE/api/sales/products"

# 5. Record a sale (FEFO batch deduction)
curl -i -b cookies.txt -X POST "$BASE/api/sales" \
  -H "Content-Type: application/json" \
  -d '{"items":[{"productId":1,"quantity":2}]}'
# -> HTTP/1.1 201 Created

# 6. Trigger a domain-rule failure (insufficient stock)
curl -i -b cookies.txt -X POST "$BASE/api/sales" \
  -H "Content-Type: application/json" \
  -d '{"items":[{"productId":1,"quantity":999999}]}'
# -> HTTP/1.1 400 Bad Request {"message":"Insufficient stock for ..."}

# 7. Sign out
curl -i -b cookies.txt -X POST "$BASE/api/auth/logout"
```

---

## Performance Benchmarks & Technical Report

See [`docs/TECHNICAL_REPORT.md`](docs/TECHNICAL_REPORT.md) for full architecture, security risk-to-control mapping, and before/after performance analysis (`334.70` → `3,462.90` RPS; overall p95 `179.14 ms` → `26.05 ms`; browser `/api/auth/me` & `/api/overview/dashboard` calls `3` → `1`).

Benchmark scripts & raw results:
* [`perf/seed_benchmark_data.sql`](perf/seed_benchmark_data.sql) and [`perf/cleanup_benchmark_data.sql`](perf/cleanup_benchmark_data.sql)
* [`perf/load_test.ps1`](perf/load_test.ps1) and [`perf/browser_perf.ps1`](perf/browser_perf.ps1)
* [`perf/results/`](perf/results/) (`before_api.json`, `after_api.json`, `before_browser.json`, `after_browser.json`)

---

## CI/CD & Deployment

* **Live Deployed Application (Render):** https://inventory-sales-api-kpn6.onrender.com
  * **Frontend & MFA Sign-In:** https://inventory-sales-api-kpn6.onrender.com/
  * **Live Swagger / OpenAPI UI:** https://inventory-sales-api-kpn6.onrender.com/swagger
  * **Running Commit Verification:** https://inventory-sales-api-kpn6.onrender.com/api/version
  * *(Render free tier sleeps after ~15 minutes of inactivity; allow ~30 seconds on the first request after idle.)*
* **GitHub Actions Pipeline:** [`.github/workflows/ci-cd.yml`](.github/workflows/ci-cd.yml) — live runs at https://github.com/gabinniyonizeye/Inventory-Sales-Management/actions
  * Spins up SQL Server 2022, applies scripts `01`–`17` + sample data via `ci/DbInit`, builds Release, runs all 10 xUnit tests, publishes the artifact, pushes the container image (`Dockerfile`) to GHCR (`ghcr.io/gabinniyonizeye/inventory-sales-management/inventory-sales-api`), triggers `DEPLOY_WEBHOOK_URL`, and verifies `GET /api/version` matches `github.sha` when `DEPLOYED_API_URL` is configured.
* **Version Verification Endpoint:** `GET /api/version` returns `{ application, version, commitSha, environment, timestampUtc }`.
* **Container Build:**

```powershell
docker build --build-arg GIT_COMMIT_SHA=$(git rev-parse HEAD) -t inventory-sales-api .
```

* **Team Contributions:** See [`docs/CONTRIBUTION_SUMMARY.md`](docs/CONTRIBUTION_SUMMARY.md).
