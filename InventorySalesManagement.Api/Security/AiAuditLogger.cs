using System.Data;
using Microsoft.Data.SqlClient;

namespace InventorySalesManagement.Api.Security;

/// <summary>
/// Logs all AI assistant interactions and security alerts for audit and compliance.
/// </summary>
public interface IAiAuditLogger
{
    Task<int?> LogQueryAsync(string userId, string accessLevel, string query, bool isValid, bool securityAlert = false, string? rejectionReason = null);
    Task LogResponseAsync(int? auditId, string userId, string query, string response, int tokenCount, bool success);
    Task<List<AiAuditLog>> GetAuditLogsAsync(int days = 30, bool alertsOnly = false, int maxRows = 100);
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
    private readonly IConfiguration _config;
    private readonly ILogger<AiAuditLogger> _logger;

    public AiAuditLogger(IConfiguration config, ILogger<AiAuditLogger> logger)
    {
        _config = config;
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

    public async Task<int?> LogQueryAsync(
        string userId,
        string accessLevel,
        string query,
        bool isValid,
        bool securityAlert = false,
        string? rejectionReason = null)
    {
        if (securityAlert)
        {
            _logger.LogWarning(
                "AI SECURITY ALERT | User={UserId} | Role={AccessLevel} | Reason={Reason} | Query={Query}",
                userId, accessLevel, rejectionReason ?? "PolicyViolation", query);
        }

        string? connectionString = GetFastConnectionString();
        if (connectionString == null)
        {
            return null;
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
            command.Parameters.Add("@Query", SqlDbType.NVarChar, -1).Value = query;
            command.Parameters.Add("@IsValid", SqlDbType.Bit).Value = isValid;
            command.Parameters.Add("@SecurityAlert", SqlDbType.Bit).Value = securityAlert;
            command.Parameters.Add("@RejectionReason", SqlDbType.NVarChar, 250).Value =
                string.IsNullOrWhiteSpace(rejectionReason) ? DBNull.Value : rejectionReason;

            object? result = await command.ExecuteScalarAsync();
            return result is int id ? id : null;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not write AI query audit entry to SQL Server for {UserId}", userId);
            return null;
        }
    }

    public async Task LogResponseAsync(int? auditId, string userId, string query, string response, int tokenCount, bool success)
    {
        string? connectionString = GetFastConnectionString();
        if (connectionString == null || !auditId.HasValue)
        {
            return;
        }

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
            command.Parameters.Add("@Response", SqlDbType.NVarChar, -1).Value = response ?? string.Empty;
            command.Parameters.Add("@TokenCount", SqlDbType.Int).Value = tokenCount;
            command.Parameters.Add("@Success", SqlDbType.Bit).Value = success;

            await command.ExecuteNonQueryAsync();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not update AI response audit entry {AuditId} for {UserId}", auditId, userId);
        }
    }

    public async Task<List<AiAuditLog>> GetAuditLogsAsync(int days = 30, bool alertsOnly = false, int maxRows = 100)
    {
        var logs = new List<AiAuditLog>();
        string? connectionString = GetFastConnectionString();
        if (connectionString == null)
        {
            return logs;
        }

        int clampedDays = Math.Clamp(days, 1, 365);
        int clampedMax = Math.Clamp(maxRows, 1, 500);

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
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to retrieve AI audit logs.");
        }

        return logs;
    }
}
