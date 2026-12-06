using System.Security.Claims;
using InventorySalesManagement.Api.Models;
using InventorySalesManagement.Api.Security;
using Microsoft.Extensions.Options;

namespace InventorySalesManagement.Api.Services;

/// <summary>
/// Orchestrates the 5-layer secure AI assistant workflow:
/// 1. Authentication: identify user & access level (Guest / Staff / Admin)
/// 2. Authorization & Rate Limiting: enforce Data Access Matrix, block secrets/injection
/// 3. Data Filtering: fetch strictly role-filtered DB context
/// 4. Prompt Safety & AI Generation + Output Sanitization
/// 5. Audit Logging: record query, response, and any security alerts
/// </summary>
public interface IAiOrchestrator
{
    Task<AiAssistantResponse> ProcessQueryAsync(ClaimsPrincipal? user, AiAssistantRequest request, string? clientIp = null);
}

public class AiOrchestrator : IAiOrchestrator
{
    private readonly IAiService _aiService;
    private readonly IAiSecurityPolicy _securityPolicy;
    private readonly IAiContextBuilder _contextBuilder;
    private readonly IAiAuditLogger _auditLogger;
    private readonly IRateLimitService _rateLimitService;
    private readonly GeminiSettings _geminiSettings;
    private readonly ILogger<AiOrchestrator> _logger;

    public AiOrchestrator(
        IAiService aiService,
        IAiSecurityPolicy securityPolicy,
        IAiContextBuilder contextBuilder,
        IAiAuditLogger auditLogger,
        IRateLimitService rateLimitService,
        IOptions<GeminiSettings> geminiSettings,
        ILogger<AiOrchestrator> logger)
    {
        _aiService = aiService;
        _securityPolicy = securityPolicy;
        _contextBuilder = contextBuilder;
        _auditLogger = auditLogger;
        _rateLimitService = rateLimitService;
        _geminiSettings = geminiSettings.Value;
        _logger = logger;
    }

    public async Task<AiAssistantResponse> ProcessQueryAsync(
        ClaimsPrincipal? user,
        AiAssistantRequest request,
        string? clientIp = null)
    {
        // Layer 1: Authentication & role determination
        AccessLevel accessLevel = _securityPolicy.DetermineAccessLevel(user);
        int? authenticatedUserId = _securityPolicy.GetAuthenticatedUserId(user);
        string userIdentifier = _securityPolicy.GetUserIdentifier(user, clientIp);

        var response = new AiAssistantResponse
        {
            Question = request.Question,
            AccessLevel = accessLevel.ToString(),
            Provider = _aiService.ProviderName
        };

        try
        {
            _logger.LogInformation("AI query from {UserId} ({AccessLevel})", userIdentifier, accessLevel);

            // Rate limit check (per authenticated user or per guest IP)
            int limit = _geminiSettings.RateLimitPerMinute > 0 ? _geminiSettings.RateLimitPerMinute : 20;
            if (!_rateLimitService.IsRequestAllowed(userIdentifier, limit))
            {
                response.RateLimited = true;
                response.Blocked = true;
                response.Answer = "You have exceeded the rate limit for AI assistant requests. Please wait a minute and try again.";
                await _auditLogger.LogQueryAsync(userIdentifier, accessLevel.ToString(), request.Question, isValid: false, securityAlert: true, rejectionReason: "RateLimitExceeded");
                return response;
            }

            _rateLimitService.RecordRequest(userIdentifier);

            // Layer 2: Authorization & security validation (before DB or AI is touched)
            QueryValidationResult validation = _securityPolicy.ValidateUserQuery(request.Question, accessLevel);
            if (!validation.IsAllowed)
            {
                response.Blocked = true;
                response.SecurityAlert = validation.IsSecurityAlert;
                response.Answer = validation.ErrorMessage;
                await _auditLogger.LogQueryAsync(
                    userIdentifier,
                    accessLevel.ToString(),
                    request.Question,
                    isValid: false,
                    securityAlert: validation.IsSecurityAlert,
                    rejectionReason: validation.RejectionReason);
                return response;
            }

            // Layer 3: Fetch role-filtered context and start audit logging in parallel
            Task<int?> auditTask = _auditLogger.LogQueryAsync(
                userIdentifier,
                accessLevel.ToString(),
                request.Question,
                isValid: true,
                securityAlert: false);
            Task<string> promptTask = _contextBuilder.BuildSystemPromptAsync(accessLevel);
            Task<string> contextTask = _contextBuilder.BuildContextAsync(accessLevel, authenticatedUserId);

            await Task.WhenAll(auditTask, promptTask, contextTask);

            int? auditId = auditTask.Result;
            string systemPrompt = promptTask.Result;
            string context = contextTask.Result;

            // Layer 4: Generate AI response & sanitize output for access level
            var (aiResponse, tokenCount) = await _aiService.GenerateResponseAsync(
                request.Question,
                systemPrompt,
                context,
                request.ConversationHistory);

            string sanitizedResponse = _securityPolicy.SanitizeResponseForAccessLevel(aiResponse, accessLevel);
            response.Answer = sanitizedResponse;

            // Layer 5: Update audit record with final response
            await _auditLogger.LogResponseAsync(auditId, userIdentifier, request.Question, sanitizedResponse, tokenCount, success: true);

            return response;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error processing AI query for {UserId}", userIdentifier);
            response.Answer = "An error occurred while processing your request. Please try again later.";
            return response;
        }
    }
}
