using InventorySalesManagement.Api.Models;
using InventorySalesManagement.Api.Security;
using InventorySalesManagement.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace InventorySalesManagement.Api.Controllers;

/// <summary>
/// Secure AI Assistant API supporting Guest, Sales Staff, and Administrator access levels
/// via a 5-layer security pipeline (Authentication, Authorization, Role-Filtered Data, Prompt Safety, Audit).
/// </summary>
[ApiController]
[Route("api/[controller]")]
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
    /// Ask the AI assistant a question. Responses are filtered based on your role (Guest, Sales Staff, Administrator).
    /// </summary>
    [AllowAnonymous]
    [HttpPost("query")]
    [Produces("application/json")]
    [ProducesResponseType(typeof(AiAssistantResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(AiAssistantResponse), StatusCodes.Status429TooManyRequests)]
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
    /// Returns the current user's AI assistant access level, allowed capabilities, example queries, and restrictions.
    /// </summary>
    [AllowAnonymous]
    [HttpGet("capabilities")]
    [Produces("application/json")]
    public IActionResult Capabilities()
    {
        bool isAuthenticated = User?.Identity?.IsAuthenticated ?? false;
        AccessLevel accessLevel = _securityPolicy.DetermineAccessLevel(User);
        string displayRole = accessLevel switch
        {
            AccessLevel.Admin => "Administrator",
            AccessLevel.Staff => "Sales Staff",
            _ => "Guest"
        };

        var capabilities = new
        {
            accessLevel = accessLevel.ToString(),
            role = displayRole,
            isAuthenticated,
            provider = _aiService.ProviderName,
            canQuery = true,
            description = accessLevel switch
            {
                AccessLevel.Admin =>
                    "Full access to inventory, sales, suppliers, and system health.",
                AccessLevel.Staff =>
                    "Check stock levels, suppliers, and your own sales.",
                _ =>
                    "Browse products & categories. Sign in for stock and sales."
            },
            exampleQueries = accessLevel switch
            {
                AccessLevel.Admin => new[]
                {
                    "Inventory & low-stock status",
                    "This month's sales & finances",
                    "List suppliers & contacts",
                    "Batches expiring soon",
                    "System health"
                },
                AccessLevel.Staff => new[]
                {
                    "Current stock levels",
                    "Low-stock products",
                    "Items expiring in 7 days",
                    "Active suppliers",
                    "My recent sales"
                },
                _ => new[]
                {
                    "What products do you offer?",
                    "Show product categories",
                    "How can you help?"
                }
            },
            restrictions = accessLevel switch
            {
                AccessLevel.Admin => new[]
                {
                    "Passwords, keys, and owner personal info are never shared."
                },
                AccessLevel.Staff => new[]
                {
                    "Supplier contacts & financials are Admin-only.",
                    "Shows your own sales only."
                },
                _ => new[]
                {
                    "Products & categories are public.",
                    "Sign in for stock, suppliers, and sales."
                }
            }
        };

        return Ok(capabilities);
    }

    /// <summary>
    /// Administrator-only endpoint to inspect AI assistant audit logs and flagged security alerts.
    /// </summary>
    [Authorize(Roles = "Administrator")]
    [HttpGet("audit")]
    [Produces("application/json")]
    [ProducesResponseType(typeof(List<AiAuditLog>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> AuditLogs([FromQuery] int days = 30, [FromQuery] bool alertsOnly = false)
    {
        List<AiAuditLog> logs = await _auditLogger.GetAuditLogsAsync(days, alertsOnly);
        return Ok(logs);
    }

    /// <summary>
    /// Public health check endpoint for the AI assistant service.
    /// </summary>
    [AllowAnonymous]
    [HttpGet("health")]
    [Produces("application/json")]
    public IActionResult Health()
    {
        return Ok(new
        {
            status = "healthy",
            provider = _aiService.ProviderName,
            enabled = _aiService.IsEnabled,
            timestamp = DateTime.UtcNow
        });
    }
}
