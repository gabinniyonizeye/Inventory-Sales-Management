using InventorySalesManagement.Api.Models;
using InventorySalesManagement.Api.Security;
using InventorySalesManagement.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace InventorySalesManagement.Api.Controllers;

/// <summary>
/// Secure AI Assistant API.
/// Sign-in is required for all endpoints (matching the rest of the Inventory &amp; Sales API).
/// </summary>
[ApiController]
[Route("api/[controller]")]
[Authorize]
public class AiAssistantController : ControllerBase
{
    private readonly IAiOrchestrator _aiOrchestrator;
    private readonly IAiSecurityPolicy _securityPolicy;
    private readonly IAiAuditLogger _auditLogger;
    private readonly IAiService _aiService;
    private readonly ILogger<AiAssistantController> _logger;

    public AiAssistantController(
        IAiOrchestrator aiOrchestrator,
        IAiSecurityPolicy securityPolicy,
        IAiAuditLogger auditLogger,
        IAiService aiService,
        ILogger<AiAssistantController> logger)
    {
        _aiOrchestrator = aiOrchestrator;
        _securityPolicy = securityPolicy;
        _auditLogger = auditLogger;
        _aiService = aiService;
        _logger = logger;
    }

    /// <summary>
    /// Ask the AI assistant a question (requires sign-in; responses are filtered by role).
    /// </summary>
    [HttpPost("query")]
    [Produces("application/json")]
    [ProducesResponseType(typeof(AiAssistantResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(AiAssistantResponse), StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType(typeof(AiAssistantResponse), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Query([FromBody] AiAssistantRequest? request)
    {
        if (request == null || string.IsNullOrWhiteSpace(request.Question))
        {
            return BadRequest(new ProblemDetails
            {
                Title = "Validation Error",
                Detail = "Question cannot be empty."
            });
        }

        try
        {
            string? clientIp = HttpContext.Connection.RemoteIpAddress?.ToString();
            AiAssistantResponse response = await _aiOrchestrator.ProcessQueryAsync(User, request, clientIp);

            if (!_aiService.IsEnabled)
            {
                return StatusCode(StatusCodes.Status503ServiceUnavailable, response);
            }

            if (response.RateLimited)
            {
                return StatusCode(StatusCodes.Status429TooManyRequests, response);
            }

            return Ok(response);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error in AI assistant query endpoint.");
            return StatusCode(StatusCodes.Status500InternalServerError, new ProblemDetails
            {
                Title = "Internal Server Error",
                Detail = "An error occurred processing your request."
            });
        }
    }

    /// <summary>
    /// Returns the signed-in user's role capabilities, quick questions, restrictions, and audit readiness.
    /// </summary>
    [HttpGet("capabilities")]
    [Produces("application/json")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Capabilities()
    {
        AccessLevel accessLevel = _securityPolicy.DetermineAccessLevel(User);
        string displayRole = accessLevel switch
        {
            AccessLevel.Admin => "Administrator",
            AccessLevel.Staff => "Sales Staff",
            _ => "Authenticated"
        };

        AuditSetupStatus auditStatus = await _auditLogger.CheckSetupAsync();

        var capabilities = new
        {
            accessLevel = accessLevel.ToString(),
            role = displayRole,
            isAuthenticated = true,
            provider = _aiService.ProviderName,
            enabled = _aiService.IsEnabled,
            canQuery = _aiService.IsEnabled,
            auditTableReady = auditStatus.IsReady,
            auditStatusMessage = auditStatus.IsReady ? null : auditStatus.Message,
            description = accessLevel == AccessLevel.Admin
                ? "Ask about inventory, low-stock alerts, supplier names, sales, financial estimates, or system health."
                : "Ask about product stock levels, near-expiry items, active supplier names, and your own sales.",
            exampleQueries = accessLevel == AccessLevel.Admin
                ? new[]
                {
                    "Inventory & low-stock status",
                    "This month's financial estimate",
                    "List suppliers",
                    "Batches expiring soon",
                    "System health"
                }
                : new[]
                {
                    "Current stock levels",
                    "Low-stock products",
                    "Items expiring in 7 days",
                    "Active suppliers",
                    "My recent sales"
                },
            restrictions = accessLevel == AccessLevel.Admin
                ? new[]
                {
                    "If Gemini is enabled, the current question and role-filtered business context are sent to Google.",
                    "Do not include passwords, keys, personal information, or other sensitive data in questions."
                }
                : new[]
                {
                    "Supplier contacts & financials are Administrator-only.",
                    "Shows your own sales history only.",
                    "If Gemini is enabled, your question and role-filtered context are sent to Google. Avoid sensitive information."
                }
        };

        return Ok(capabilities);
    }

    /// <summary>
    /// Administrator-only endpoint to inspect redacted AI audit logs and flagged security alerts.
    /// Returns 503 with setup instructions if dbo.AiAssistantAudit has not been created yet.
    /// </summary>
    [Authorize(Roles = "Administrator")]
    [HttpGet("audit")]
    [Produces("application/json")]
    [ProducesResponseType(typeof(List<AiAuditLog>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> AuditLogs([FromQuery] int days = 30, [FromQuery] bool alertsOnly = false)
    {
        AuditQueryResult result = await _auditLogger.GetAuditLogsAsync(days, alertsOnly);
        if (result.TableMissing)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new
            {
                auditTableReady = false,
                message = result.SetupMessage,
                scriptPath = "Database/InventorySalesDatabase/10_AiAssistant_Audit_Table.sql"
            });
        }

        return Ok(result.Logs);
    }

    /// <summary>
    /// Authenticated health check endpoint including AI provider state and audit table readiness.
    /// </summary>
    [HttpGet("health")]
    [Produces("application/json")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Health()
    {
        AuditSetupStatus auditStatus = await _auditLogger.CheckSetupAsync();
        string overallStatus = !_aiService.IsEnabled
            ? "disabled"
            : (auditStatus.IsReady ? "healthy" : "degraded");

        return Ok(new
        {
            status = overallStatus,
            provider = _aiService.ProviderName,
            enabled = _aiService.IsEnabled,
            auditTableReady = auditStatus.IsReady,
            auditMessage = auditStatus.Message,
            timestamp = DateTime.UtcNow
        });
    }
}
