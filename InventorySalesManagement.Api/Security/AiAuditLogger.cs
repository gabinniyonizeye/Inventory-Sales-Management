using System.Data;
using Microsoft.Data.SqlClient;

namespace InventorySalesManagement.Api.Security;

public sealed class AuditSetupStatus
{
    public bool IsReady { get; init; }
    public bool TableMissing { get; init; }
    public string Message { get; init; } = string.Empty;
}

public sealed class AuditWriteResult
{
    public int? AuditId { get; init; }
    public bool Logged { get; init; }
    public bool TableMissing { get; init; }
    public string? Warning { get; init; }
}

public sealed class AuditQueryResult
{
    public bool TableMissing { get; init; }
    public string? SetupMessage { get; init; }
    public List<AiAuditLog> Logs { get; init; } = new();
}

/// <summary>
/// Logs AI assistant interactions and security alerts with sensitive-data redaction,
/// and clearly reports when dbo.AiAssistantAudit has not been created yet.
/// </summary>
public interface IAiAuditLogger
{
    Task<AuditSetupStatus> CheckSetupAsync();
    Task<AuditWriteResult> LogQueryAsync(string userId, string accessLevel, string query, bool isValid, bool securityAlert = false, string? rejectionReason = null);
    Task LogResponseAsync(int? auditId, string userId, string response, int tokenCount, bool success);
    Task<AuditQueryResult> GetAuditLogsAsync(int days = 30, bool alertsOnly = false, int maxRows = 100);
}

public class AiAuditLog
{
    public int Id { get; set; }
    public string UserId { get; set; } = string.Empty;
    public string AccessLevel { get; set; } = string.Empty;
    public string Query { get; set; } = string.Empty;
    public string? Response { get; set; }
    public int TokenCount { get; set; }
    public bool IsValid { get; set; }
    public bool Success { get; set; }
    public bool SecurityAlert { get; set; }
    public string? RejectionReason { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class AiAuditLogger : IAiAuditLogger
{
    public const string MissingTableInstruction =
        "AI audit logging is not set up: table dbo.AiAssistantAudit was not found. Run Database/InventorySalesDatabase/10_AiAssistant_Audit_Table.sql against InventorySalesDB in SSMS.";

    private readonly IConfiguration _config;
    private readonly IAiSecurityPolicy _securityPolicy;
    private readonly ILogger<AiAuditLogger> _logger;

    public AiAuditLogger(
        IConfiguration config,
        IAiSecurityPolicy securityPolicy,
        ILogger<AiAuditLogger> logger)
    {
        _config = config;
        _securityPolicy = securityPolicy;
        _logger = logger;
    }

    private string? GetFastConnectionString()
    {
        string? raw = _config.GetConnectionString("DefaultConnection");
        if (string.IsNullOrWhiteSpace(raw) || raw.Contains("YOUR_SQL_SERVER", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        try
        {
            var builder = new SqlConnectionStringBuilder(raw) { ConnectTimeout = 3 };
            return builder.ConnectionString;
        }
        catch
        {
            return raw;
        }
    }

    public async Task<AuditSetupStatus> CheckSetupAsync()
    {
        string? connectionString = GetFastConnectionString();
        if (connectionString == null)
        {
            return new AuditSetupStatus
            {
                IsReady = false,
                TableMissing = false,
                Message = "Database connection is not configured. Configure appsettings.Development.json and run Database/InventorySalesDatabase/10_AiAssistant_Audit_Table.sql."
            };
        }

        try
        {
            await using var connection = new SqlConnection(connectionString);
            await connection.OpenAsync();
            await using var cmd = new SqlCommand("SELECT CASE WHEN OBJECT_ID('dbo.AiAssistantAudit', 'U') IS NOT NULL THEN 1 ELSE 0 END", connection);
            bool exists = Convert.ToInt32(await cmd.ExecuteScalarAsync()) == 1;
            return exists
                ? new AuditSetupStatus { IsReady = true, TableMissing = false, Message = "Audit logging is active." }
                : new AuditSetupStatus { IsReady = false, TableMissing = true, Message = MissingTableInstruction };
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not verify AI audit table setup.");
            return new AuditSetupStatus
            {
                IsReady = false,
                TableMissing = false,
                Message = "Unable to connect to SQL Server to verify dbo.AiAssistantAudit."
            };
        }
    }

    public async Task<AuditWriteResult> LogQueryAsync(
        string userId,
        string accessLevel,
        string query,
        bool isValid,
        bool securityAlert = false,
        string? rejectionReason = null)
    {
        // Always redact sensitive details before writing to application logs OR database audit records
        string safeQuery = _securityPolicy.SanitizeForLogging(query);

        if (securityAlert)
        {
            _logger.LogWarning(
                "AI SECURITY ALERT | User={UserId} | Role={AccessLevel} | Reason={Reason}",
                userId, accessLevel, rejectionReason ?? "PolicyViolation");
        }

        string? connectionString = GetFastConnectionString();
        if (connectionString == null)
        {
            return new AuditWriteResult
            {
                Logged = false,
                Warning = "Database connection is not configured; query was not written to dbo.AiAssistantAudit."
            };
        }

        try
        {
            await using var connection = new SqlConnection(connectionString);
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = """
                INSERT INTO dbo.AiAssistantAudit
                    (UserId, AccessLevel, Query, IsValid, Success, SecurityAlert, RejectionReason, CreatedAt)
                OUTPUT INSERTED.Id
                VALUES
                    (@UserId, @AccessLevel, @Query, @IsValid, 0, @SecurityAlert, @RejectionReason, GETDATE())
                """;

            command.Parameters.Add("@UserId", SqlDbType.NVarChar, 255).Value = userId ?? "Unknown";
            command.Parameters.Add("@AccessLevel", SqlDbType.NVarChar, 50).Value = accessLevel;
            command.Parameters.Add("@Query", SqlDbType.NVarChar, -1).Value = safeQuery;
            command.Parameters.Add("@IsValid", SqlDbType.Bit).Value = isValid;
            command.Parameters.Add("@SecurityAlert", SqlDbType.Bit).Value = securityAlert;
            command.Parameters.Add("@RejectionReason", SqlDbType.NVarChar, 250).Value =
                string.IsNullOrWhiteSpace(rejectionReason) ? DBNull.Value : rejectionReason;

            object? result = await command.ExecuteScalarAsync();
            int? insertedId = result is int id ? id : null;
            return new AuditWriteResult { AuditId = insertedId, Logged = insertedId.HasValue };
        }
        catch (SqlException ex) when (ex.Number == 208)
        {
            _logger.LogWarning("AI audit table dbo.AiAssistantAudit is missing. Run Database/InventorySalesDatabase/10_AiAssistant_Audit_Table.sql.");
            return new AuditWriteResult
            {
                Logged = false,
                TableMissing = true,
                Warning = MissingTableInstruction
            };
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not write AI query audit entry to SQL Server for {UserId}", userId);
            return new AuditWriteResult
            {
                Logged = false,
                Warning = "Audit entry could not be recorded right now."
            };
        }
    }

    public async Task LogResponseAsync(int? auditId, string userId, string response, int tokenCount, bool success)
    {
        string? connectionString = GetFastConnectionString();
        if (connectionString == null || !auditId.HasValue)
        {
            return;
        }

        string safeResponse = _securityPolicy.SanitizeForLogging(response);

        try
        {
            await using var connection = new SqlConnection(connectionString);
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = """
                UPDATE dbo.AiAssistantAudit
                SET Response = @Response,
                    TokenCount = @TokenCount,
                    Success = @Success
                WHERE Id = @Id
                """;

            command.Parameters.Add("@Id", SqlDbType.Int).Value = auditId.Value;
            command.Parameters.Add("@Response", SqlDbType.NVarChar, -1).Value = safeResponse;
            command.Parameters.Add("@TokenCount", SqlDbType.Int).Value = tokenCount;
            command.Parameters.Add("@Success", SqlDbType.Bit).Value = success;

            await command.ExecuteNonQueryAsync();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not update AI response audit entry {AuditId} for {UserId}", auditId, userId);
        }
    }

    public async Task<AuditQueryResult> GetAuditLogsAsync(int days = 30, bool alertsOnly = false, int maxRows = 100)
    {
        string? connectionString = GetFastConnectionString();
        if (connectionString == null)
        {
            return new AuditQueryResult
            {
                TableMissing = true,
                SetupMessage = "Database connection is not configured. Configure appsettings.Development.json and run Database/InventorySalesDatabase/10_AiAssistant_Audit_Table.sql."
            };
        }

        int clampedDays = Math.Clamp(days, 1, 365);
        int clampedMax = Math.Clamp(maxRows, 1, 500);
        var logs = new List<AiAuditLog>();

        try
        {
            await using var connection = new SqlConnection(connectionString);
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = """
                SELECT TOP (@MaxRows)
                    Id, UserId, AccessLevel, Query, Response, TokenCount, IsValid, Success, SecurityAlert, RejectionReason, CreatedAt
                FROM dbo.AiAssistantAudit
                WHERE CreatedAt >= DATEADD(DAY, -@Days, GETDATE())
                  AND (@AlertsOnly = 0 OR SecurityAlert = 1)
                ORDER BY CreatedAt DESC, Id DESC
                """;

            command.Parameters.Add("@MaxRows", SqlDbType.Int).Value = clampedMax;
            command.Parameters.Add("@Days", SqlDbType.Int).Value = clampedDays;
            command.Parameters.Add("@AlertsOnly", SqlDbType.Bit).Value = alertsOnly;

            await using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                logs.Add(new AiAuditLog
                {
                    Id = reader.GetInt32(0),
                    UserId = reader.GetString(1),
                    AccessLevel = reader.GetString(2),
                    Query = reader.GetString(3),
                    Response = reader.IsDBNull(4) ? null : reader.GetString(4),
                    TokenCount = reader.GetInt32(5),
                    IsValid = reader.GetBoolean(6),
                    Success = reader.GetBoolean(7),
                    SecurityAlert = reader.GetBoolean(8),
                    RejectionReason = reader.IsDBNull(9) ? null : reader.GetString(9),
                    CreatedAt = reader.GetDateTime(10)
                });
            }

            return new AuditQueryResult { TableMissing = false, Logs = logs };
        }
        catch (SqlException ex) when (ex.Number == 208)
        {
            _logger.LogWarning("AI audit endpoint called while dbo.AiAssistantAudit table is missing.");
            return new AuditQueryResult
            {
                TableMissing = true,
                SetupMessage = MissingTableInstruction
            };
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to retrieve AI audit logs.");
            return new AuditQueryResult
            {
                TableMissing = true,
                SetupMessage = "Could not connect to SQL Server to read dbo.AiAssistantAudit."
            };
        }
    }
}
