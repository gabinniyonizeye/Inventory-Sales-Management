# AI Assistant Configuration & Security Guide

## 1. Database Setup

Run `Database/InventorySalesDatabase/10_AiAssistant_Audit_Table.sql` in SSMS against `InventorySalesDB` to create (or update) the `dbo.AiAssistantAudit` table for interaction logging and security alerts.

## 2. Enabling Live Gemini AI (Optional)

Without a Gemini API key, the assistant automatically runs in **Local Fallback Mode (`MockAiService`)**, answering directly from the same 5-layer role-filtered database context so you can develop and test safely offline.

To enable live Gemini AI responses:

1. Obtain an API key from Google AI Studio (`https://aistudio.google.com/app/apikey`).
2. Store it securely using .NET User Secrets (never commit keys to `appsettings.json` or Git):

```powershell
cd InventorySalesManagement.Api
dotnet user-secrets set "Gemini:ApiKey" "YOUR_API_KEY_HERE"
```

Or set the environment variable:

```powershell
$env:GEMINI__APIKEY = "YOUR_API_KEY_HERE"
```

Default settings in `appsettings.json`:

```json
{
  "Gemini": {
    "ApiKey": "",
    "Model": "gemini-3.5-flash-lite",
    "FallbackModel": "gemini-3.8-flash",
    "MaxTokens": 1024,
    "Temperature": 0.4,
    "Enabled": true,
    "RateLimitPerMinute": 20
  }
}
```

## 3. 5-Layer Security Architecture

| Layer | Component | Responsibility |
|---|---|---|
| **1. Authentication** | Cookie Auth + `AiSecurityPolicy` | Classifies user as `Guest`, `Sales Staff`, or `Administrator` (validated against `dbo.Users`) |
| **2. Authorization & Validation** | `AiSecurityPolicy` + `RateLimitService` | Blocks credentials, owner info, prompt/SQL injection, and unauthorized role topics before DB or AI is touched |
| **3. Data Filtering** | `AiContextBuilder` | Runs role-scoped SQL queries (Guest = public catalog only; Staff = stock, supplier names, own sales only; Admin = full operational + safe health) |
| **4. Prompt Safety & Sanitization** | `AiContextBuilder` + `AiSecurityPolicy` | Role-specific system prompt + post-response secret/pattern redaction |
| **5. Audit & Alerts** | `AiAuditLogger` + `dbo.AiAssistantAudit` | Records every query, response, token count, and flagged security alerts |

## 4. API Endpoints & UI

- **UI:** `/ai-assistant.html` (also linked from the login screen for Guests and the workspace for signed-in users)
- `POST /api/aiassistant/query` — Ask the AI assistant (available to Guest, Sales Staff, and Administrator with role-filtered behavior)
- `GET /api/aiassistant/capabilities` — Returns current access level, example queries, and restrictions
- `GET /api/aiassistant/health` — Public health & provider status
- `GET /api/aiassistant/audit?days=30&alertsOnly=false` — **Administrator only**: view recent audit logs and security alerts
