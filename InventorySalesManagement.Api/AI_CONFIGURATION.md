# AI Assistant Configuration, Security & Data Privacy Guide

## 1. Database Audit Setup (Required)

Run `Database/InventorySalesDatabase/10_AiAssistant_Audit_Table.sql` in SSMS against `InventorySalesDB` (see `Database/InventorySalesDatabase/README.md` for the full script order).

If `dbo.AiAssistantAudit` has not been created yet:
- `GET /api/aiassistant/audit` returns **`503 Service Unavailable`** with explicit SQL setup instructions.
- `GET /api/aiassistant/health` reports `"status": "degraded"` and `"auditTableReady": false`.
- `GET /api/aiassistant/capabilities`, `POST /api/aiassistant/query`, and the UI display a clear warning banner instructing an administrator to run `10_AiAssistant_Audit_Table.sql`.

---

## 2. Authentication & Role Access

Sign-in is **required** for all AI Assistant endpoints (consistent with `/api/products`, `/api/sales`, etc.):

| Caller | `/api/aiassistant/query`, `/capabilities`, `/health` | `/api/aiassistant/audit` | Floating Assistant Widget |
|---|---|---|---|
| **Not signed in (Guest)** | `401 Unauthorized` | `401 Unauthorized` | Hidden |
| **Sales Staff** | `200 OK` (stock, near-expiry, active supplier names, own recent sales only) | `403 Forbidden` | Visible after sign-in |
| **Administrator** | `200 OK` (operational summaries, aggregate sales, financial estimate, user counts, system health) | `200 OK` (`503` if table missing) | Visible after sign-in |

---

## 3. Data Minimization — What Is Sent to Gemini

When live Gemini AI is enabled, the application sends the current question, system instructions, and topic-specific, role-filtered database context to Google. The question is user-provided and may contain sensitive information, so do not enter passwords, API keys, personal information, or confidential business details. Client-provided conversation history is ignored by the external provider; each question is handled independently. The context builder selects database rows according to the topic:

| Question Topic | Sales Staff Context Sent | Administrator Context Sent |
|---|---|---|
| **Greeting / Help** (`"hello"`, `"help"`) | **None** (zero database rows) | **None** (zero database rows) |
| **Inventory / Stock / Expiry** | Active products, selling price, available stock, 7-day near-expiry | Inventory overview counts + product stock & expiry status |
| **Suppliers** | Active supplier **names only** | Supplier **names & active status only** |
| **Sales** | Signed-in user's **own** sales count/dates only (`SoldByUserId`) | Aggregate today & 30-day sales counts/totals |
| **Financial Estimate** | **Blocked** | Month-to-date aggregate estimate (`usp_Dashboard_FinancialSummary`) |
| **Users** | **Blocked** | **Aggregate role counts only** (no usernames or full names) |
| **System Health** | **Blocked** | DB reachable (`Healthy`), controller count, audit table status & alert count |

### Privacy and audit limitations

The database context is designed to omit password hashes, supplier contact details, and usernames. This does not prevent a user from typing sensitive information directly into a question, and an external model can produce unexpected output. The Gemini API key is sent in the `x-goog-api-key` header, rather than in the URL.

Audit records can contain questions and responses after pattern-based redaction. Pattern matching cannot guarantee that every sensitive value or confidential business detail is removed. Application and database administrators should restrict access to audit records, and users should avoid entering sensitive information. The provider receives the current question and selected context when live Gemini is enabled; review the provider's data handling before enabling it with real business data.

---

## 4. Configuring Gemini AI (Optional) & Operating Modes

| `Gemini:Enabled` | `Gemini:ApiKey` | Active Provider | Behavior |
|---|---|---|---|
| `false` | *(any)* | `Disabled` | Assistant disabled (`503` on `/query`, disabled notice in UI, no external calls) |
| `true` | `""` (empty) | `LocalFallback` | Works offline using the same role-filtered, question-scoped context |
| `true` | Set locally | `Gemini` | Live Gemini API (`gemini-3.5-flash-lite`, fallback `gemini-3.8-flash`) via `x-goog-api-key` header |

Keep your API key out of `appsettings.json` and Git. Put it either in local gitignored `InventorySalesManagement.Api/appsettings.Development.json`:

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=YOUR_SQL_SERVER;Database=InventorySalesDB;Trusted_Connection=True;TrustServerCertificate=True"
  },
  "Gemini": {
    "ApiKey": "YOUR_API_KEY_HERE"
  }
}
```

Or via .NET User Secrets / environment variables:

```powershell
dotnet user-secrets set "Gemini:ApiKey" "YOUR_API_KEY_HERE" --project InventorySalesManagement.Api/InventorySalesManagement.Api.csproj
# or:
$env:Gemini__ApiKey = "YOUR_API_KEY_HERE"
```
