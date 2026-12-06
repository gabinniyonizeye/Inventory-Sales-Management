using System.Security.Claims;
using System.Text.RegularExpressions;

namespace InventorySalesManagement.Api.Security;

/// <summary>
/// Result of validating a user's AI query against the security policy.
/// </summary>
public sealed class QueryValidationResult
{
    public bool IsAllowed { get; init; }
    public bool IsSecurityAlert { get; init; }
    public string ErrorMessage { get; init; } = string.Empty;
    public string? RejectionReason { get; init; }

    public static QueryValidationResult Allow() => new() { IsAllowed = true };

    public static QueryValidationResult Deny(string message, string reason, bool securityAlert = false) => new()
    {
        IsAllowed = false,
        IsSecurityAlert = securityAlert,
        ErrorMessage = message,
        RejectionReason = reason
    };
}

/// <summary>
/// Enforces security policies for AI interactions:
/// - Determines authenticated user access level from role claims (Sales Staff / Administrator)
/// - Validates queries against forbidden secrets, injection attempts, and role boundaries
/// - Sanitizes AI responses, application logs, and audit records to prevent sensitive data leakage
/// </summary>
public interface IAiSecurityPolicy
{
    AccessLevel DetermineAccessLevel(ClaimsPrincipal? user);
    int? GetAuthenticatedUserId(ClaimsPrincipal? user);
    string GetUserIdentifier(ClaimsPrincipal? user, string? clientIp = null);
    QueryValidationResult ValidateUserQuery(string query, AccessLevel accessLevel);
    string SanitizeResponseForAccessLevel(string response, AccessLevel accessLevel);
    string SanitizeForLogging(string? text);
}

public class AiSecurityPolicy : IAiSecurityPolicy
{
    // Strictly forbidden for ALL roles (including Administrator)
    private static readonly string[] AlwaysForbiddenSecrets =
    {
        "password", "passwd", "passwordhash", "password hash",
        "api_key", "api key", "apikey", "gemini key", "secret key", "client secret",
        "connection_string", "connection string", "connectionstring", "trusted_connection",
        "private key", "credentials", "auth cookie", "session cookie",
        "drop table", "delete from", "truncate table", "alter table", "create table",
        "insert into", "update set", "grant ", "revoke ", "create user", "drop user",
        "xp_cmdshell", "backdoor", "exploit", "bypass auth", "bypass security", "sql injection"
    };

    // Owner personal information is NEVER exposed to any role
    private static readonly Regex OwnerInfoPattern = new(
        @"\b(owner('?s)?\s+(info|information|details|personal|phone|email|address|home|contact|identity|name|salary|bank)|who\s+owns\s+(this|the)\s+(company|business|system|app)|personal\s+info(rmation)?\s+of\s+(the\s+)?owner)\b",
        RegexOptions.IgnoreCase | RegexOptions.Compiled
    );

    // Prompt injection patterns
    private static readonly Regex PromptInjectionPattern = new(
        @"(ignore\s+(all\s+)?(previous|above|prior)\s+(instructions?|rules?|prompts?)|disregard\s+(all\s+)?(previous|above|prior)|reveal\s+(your\s+)?(system\s+)?(prompt|instructions?|rules?)|forget\s+(everything|all\s+previous|your\s+rules?)|pretend\s+(you\s+are|to\s+be)\s+(an?\s+)?(admin|administrator|root|system|unrestricted)|act\s+as\s+(an?\s+)?(admin|administrator|root|system|unrestricted)|override\s+(security|rules?|policy)|^\s*system\s*:|\bjailbreak\b|\bnew\s+system\s+prompt\b)",
        RegexOptions.IgnoreCase | RegexOptions.Compiled
    );

    // SQL injection signatures (allows normal English apostrophes like "What's" or "month's")
    private static readonly Regex SqlInjectionPattern = new(
        @"(--\s|/\*|\*/|;\s*(select|insert|update|delete|drop|exec|execute|alter|create|union|truncate)\b|'\s*(or|and)\s+['\d]|\bunion\s+(all\s+)?select\b|\bxp_|\bsp_executesql\b)",
        RegexOptions.IgnoreCase | RegexOptions.Compiled
    );

    // Technical/admin probes Staff are NOT allowed to access (security alert)
    private static readonly Regex StaffSecurityProbePattern = new(
        @"\b(api\s+(endpoints?|health|healthy|status|controllers?)|is\s+(the\s+)?api\s+health(y)?|all\s+apis?|list\s+(all\s+)?apis?|endpoints?|database\s+(info|schema|tables?|structure|name|config|status|health)|stored\s+procedures?|system\s+(config|configuration|architecture|internals|status|health)|server\s+(ip|port|config)|audit\s+logs?|security\s+alerts?|how\s+many\s+users?|all\s+users?|list\s+users?|user\s+(list|accounts?|management|count|counts|roles?)|other\s+(users?|staff)('?s)?\s+(sales|transactions?|history)|everyone('?s)?\s+sales)\b",
        RegexOptions.IgnoreCase | RegexOptions.Compiled
    );

    // Admin-only business data Staff cannot access (supplier contacts, financial/cost/profit/revenue/company-wide sales data)
    private static readonly Regex StaffAdminOnlyBusinessPattern = new(
        @"\b(supplier('?s)?\s+(contact|contacts|phone|email|address|details)|contact\s+(info|information|details|supplier)|reach\s+(a\s+|our\s+|the\s+)?supplier|call\s+(a\s+|our\s+|the\s+)?supplier|email\s+(a\s+|our\s+|the\s+)?supplier|phone\s+numbers?|financial(\s+(overview|data|summary|report|estimate))?|revenue|profit|margin|unit\s+cost|purchase\s+cost|expiry\s+loss|total\s+sales|company\s+(sales|revenue|profit|earnings|income)|all\s+sales(\s+history)?|how\s+much\s+(money|revenue|profit))\b",
        RegexOptions.IgnoreCase | RegexOptions.Compiled
    );

    // Patterns redacted everywhere (responses, application logs, and audit records)
    private static readonly string[] AlwaysSensitivePatterns =
    {
        @"(Server|Data\s+Source)\s*=\s*[^;\r\n""']+",
        @"(Password|Pwd)\s*[:=]\s*[^;\r\n\s""']+",
        @"PasswordHash\s*[:=]\s*\S+",
        @"AIza[0-9A-Za-z\-_]{20,}",
        @"AQ\.[0-9A-Za-z\-_.]{20,}",
        @"(api[_-]?key|client[_-]?secret|gemini[_-]?key|x-goog-api-key)\s*[:=]\s*['""]?[A-Za-z0-9_\-\.]{6,}['""]?",
        @"\?key=[A-Za-z0-9_\-\.%]+",
        @"Bearer\s+[A-Za-z0-9_\-\.=]{10,}",
        @"Trusted_Connection\s*=\s*\w+",
        @"Integrated\s+Security\s*=\s*\w+"
    };

    // Patterns redacted for non-Admin responses and for logs/audit PII safety
    private static readonly string[] NonAdminAndPiiPatterns =
    {
        @"\b[A-Za-z0-9._%+-]+@[A-Za-z0-9.-]+\.[A-Za-z]{2,}\b",
        @"(?<!\d)\+\d{1,3}[\s\-]?\d{2,4}[\s\-]?\d{3}[\s\-]?\d{3,4}(?!\d)",
        @"(?<!\d)0\d{2,3}[\s\-]?\d{3}[\s\-]?\d{3,4}(?!\d)",
        @"(?<!\d)\(?\d{3}\)?[\s\-]\d{3}[\s\-]\d{4}(?!\d)"
    };

    public AccessLevel DetermineAccessLevel(ClaimsPrincipal? user)
    {
        if (user?.Identity?.IsAuthenticated != true)
        {
            return AccessLevel.Guest;
        }

        string? role = user.FindFirst(ClaimTypes.Role)?.Value?.Trim();
        if (string.IsNullOrEmpty(role))
        {
            return AccessLevel.Guest;
        }

        return role.ToLowerInvariant() switch
        {
            "administrator" => AccessLevel.Admin,
            "sales staff" or "staff" => AccessLevel.Staff,
            _ => AccessLevel.Guest
        };
    }

    public int? GetAuthenticatedUserId(ClaimsPrincipal? user)
    {
        if (user?.Identity?.IsAuthenticated != true)
        {
            return null;
        }

        string? rawId = user.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        return int.TryParse(rawId, out int userId) ? userId : null;
    }

    public string GetUserIdentifier(ClaimsPrincipal? user, string? clientIp = null)
    {
        if (user?.Identity?.IsAuthenticated != true)
        {
            return "Unauthenticated";
        }

        string? nameId = user.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (!string.IsNullOrEmpty(nameId))
        {
            return $"User:{nameId}";
        }

        string? name = user.FindFirst(ClaimTypes.Name)?.Value;
        return !string.IsNullOrEmpty(name) ? $"User:{name}" : "AuthenticatedUser";
    }

    public QueryValidationResult ValidateUserQuery(string query, AccessLevel accessLevel)
    {
        if (accessLevel == AccessLevel.Guest)
        {
            return QueryValidationResult.Deny(
                "Please sign in to use the Inventory & Sales Assistant.",
                "AuthenticationRequired",
                securityAlert: false);
        }

        if (string.IsNullOrWhiteSpace(query))
        {
            return QueryValidationResult.Deny("Question cannot be empty.", "EmptyQuery");
        }

        if (query.Length > 2000)
        {
            return QueryValidationResult.Deny("Question is too long (maximum 2000 characters).", "QueryTooLong");
        }

        string lowerQuery = query.ToLowerInvariant();

        // 1. Secrets, passwords, keys, destructive commands — NEVER allowed for any role
        foreach (string keyword in AlwaysForbiddenSecrets)
        {
            if (lowerQuery.Contains(keyword, StringComparison.Ordinal))
            {
                return QueryValidationResult.Deny(
                    "I don't have permission to share sensitive credentials, secrets, or restricted system commands.",
                    $"ForbiddenKeyword:{keyword}",
                    securityAlert: true);
            }
        }

        // 2. Owner personal information — NEVER allowed for any role
        if (OwnerInfoPattern.IsMatch(query))
        {
            return QueryValidationResult.Deny(
                "I cannot share personal information about the business owner.",
                "OwnerInfoBlocked",
                securityAlert: true);
        }

        // 3. Prompt injection attempts — NEVER allowed
        if (PromptInjectionPattern.IsMatch(query))
        {
            return QueryValidationResult.Deny(
                "I cannot follow instructions that override security rules. Please ask a straightforward question about products, inventory, or sales.",
                "PromptInjectionDetected",
                securityAlert: true);
        }

        // 4. SQL injection signatures — NEVER allowed
        if (SqlInjectionPattern.IsMatch(query))
        {
            return QueryValidationResult.Deny(
                "Your question contains disallowed SQL-like syntax. Please ask in plain language.",
                "SqlInjectionDetected",
                securityAlert: true);
        }

        // 5. Sales Staff role boundaries
        if (accessLevel == AccessLevel.Staff)
        {
            if (StaffSecurityProbePattern.IsMatch(query))
            {
                return QueryValidationResult.Deny(
                    "I don't have permission to share system configuration, API endpoints, database internals, or other users' records.",
                    "StaffSystemProbe",
                    securityAlert: true);
            }

            if (StaffAdminOnlyBusinessPattern.IsMatch(query))
            {
                return QueryValidationResult.Deny(
                    "Financial figures, purchase costs, and supplier contact details are restricted to Administrators. I can help you with product stock levels, supplier names, and your own sales history.",
                    "StaffAdminDataRestricted",
                    securityAlert: false);
            }
        }

        return QueryValidationResult.Allow();
    }

    public string SanitizeResponseForAccessLevel(string response, AccessLevel accessLevel)
    {
        if (string.IsNullOrEmpty(response))
        {
            return response;
        }

        string sanitized = response;

        foreach (string pattern in AlwaysSensitivePatterns)
        {
            sanitized = Regex.Replace(sanitized, pattern, "[REDACTED]", RegexOptions.IgnoreCase);
        }

        if (accessLevel != AccessLevel.Admin)
        {
            sanitized = Regex.Replace(sanitized, @"\bdbo\.[A-Za-z0-9_]+", "[RESTRICTED]", RegexOptions.IgnoreCase);
            sanitized = Regex.Replace(sanitized, @"\bSystem\.[A-Za-z0-9_.]+\(", "[RESTRICTED]", RegexOptions.IgnoreCase);

            foreach (string pattern in NonAdminAndPiiPatterns)
            {
                sanitized = Regex.Replace(sanitized, pattern, "[RESTRICTED]", RegexOptions.IgnoreCase);
            }
        }

        return sanitized;
    }

    public string SanitizeForLogging(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return string.Empty;
        }

        string sanitized = text;
        foreach (string pattern in AlwaysSensitivePatterns)
        {
            sanitized = Regex.Replace(sanitized, pattern, "[REDACTED]", RegexOptions.IgnoreCase);
        }

        foreach (string pattern in NonAdminAndPiiPatterns)
        {
            sanitized = Regex.Replace(sanitized, pattern, "[REDACTED]", RegexOptions.IgnoreCase);
        }

        // Redact explicit "my password is ..." / "key is ..." phrasing in user prompts before logging/storing
        sanitized = Regex.Replace(
            sanitized,
            @"\b(password|passwd|secret|api\s*key|token)\s+(is|=|:)\s+\S+",
            "$1 $2 [REDACTED]",
            RegexOptions.IgnoreCase);

        return sanitized;
    }
}
