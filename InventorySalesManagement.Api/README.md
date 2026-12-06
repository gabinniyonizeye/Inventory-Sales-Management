# Inventory and Sales Web API

The ASP.NET Core Web API provides the endpoints used by the inventory and sales interface in `wwwroot`. The browser uses HTML, JavaScript and Bootstrap; controllers validate requests and access SQL Server using stored procedures and parameterized queries.

For features, prerequisites, complete database setup, local configuration and development credentials, see the [repository README](../README.md) and [database setup](../Database/InventorySalesDatabase/README.md).

Open `InventorySalesManagement.Api.slnx` in Visual Studio and run the HTTPS profile. The base address opens the application; append `/swagger` to explore API endpoints in Development. Sign in to the application first when testing protected endpoints in the same browser session.

For the assistant audit table, run `10_AiAssistant_Audit_Table.sql` as described in the database setup guide. See [AI configuration](AI_CONFIGURATION.md) for the optional external provider and data-sharing details.

The assistant requires sign-in. With `Gemini:Enabled` set to `true` and no API key, it uses a local fallback; setting it to `false` disables the assistant. An optional Gemini key belongs in local configuration or an environment variable, not in Git. When Gemini is active, the current question and selected role-filtered business context are sent to Google. Do not enter sensitive information in questions. Audit records use pattern-based redaction, which cannot guarantee removal of all sensitive content.

The administrator manages users, products, categories, suppliers and incoming stock. Both roles can view stock, record sales and review reports. The dashboard uses a seven-day near-expiry warning. Financial estimates are available to administrators and exclude costs the system does not record.
