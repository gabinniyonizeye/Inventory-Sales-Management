using System.Security.Claims;
using InventorySalesManagement.Api.Models;
using InventorySalesManagement.Api.Security;
using Microsoft.Extensions.Options;

namespace InventorySalesManagement.Api.Services;

/// <summary>
/// Orchestrates the secure AI assistant workflow for authenticated users:
/// 1. Authentication & role classification (Sales Staff / Administrator)
/// 2. Rate limiting & security validation (before DB or AI is touched)
/// 3. Minimal, question-scoped, role-filtered context building
/// 4. AI generation (Gemini / LocalFallback / Disabled) + output sanitization
/// 5. Redacted audit logging with clear missing-table visibility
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
            _logger.LogInformation("AI query received from {UserId} ({AccessLevel})", userIdentifier, accessLevel);

            if (!_aiService.IsEnabled)
            {
                response.Blocked = true;
                response.Answer = "The AI assistant is currently disabled by administrator configuration.";
                var disabledAudit = await _auditLogger.LogQueryAsync(
                    userIdentifier, accessLevel.ToString(), request.Question,
                    isValid: false, securityAlert: false, rejectionReason: "AssistantDisabled");
                response.AuditLogged = disabledAudit.Logged;
                response.AuditWarning = disabledAudit.Warning;
                return response;
            }

            // Rate limiting
            int limit = _geminiSettings.RateLimitPerMinute > 0 ? _geminiSettings.RateLimitPerMinute : 20;
            if (!_rateLimitService.IsRequestAllowed(userIdentifier, limit))
            {
                response.RateLimited = true;
                response.Blocked = true;
                response.Answer = "You have exceeded the rate limit for AI assistant requests. Please wait a minute and try again.";
                var rateAudit = await _auditLogger.LogQueryAsync(
                    userIdentifier, accessLevel.ToString(), request.Question,
                    isValid: false, securityAlert: true, rejectionReason: "RateLimitExceeded");
                response.AuditLogged = rateAudit.Logged;
                response.AuditWarning = rateAudit.Warning;
                return response;
            }

            _rateLimitService.RecordRequest(userIdentifier);

            // Security validation (before DB or AI is touched)
            QueryValidationResult validation = _securityPolicy.ValidateUserQuery(request.Question, accessLevel);
            if (!validation.IsAllowed)
            {
                response.Blocked = true;
                response.SecurityAlert = validation.IsSecurityAlert;
                response.Answer = validation.ErrorMessage;
                var deniedAudit = await _auditLogger.LogQueryAsync(
                    userIdentifier, accessLevel.ToString(), request.Question,
                    isValid: false, securityAlert: validation.IsSecurityAlert, rejectionReason: validation.RejectionReason);
                response.AuditLogged = deniedAudit.Logged;
                response.AuditWarning = deniedAudit.Warning;
                return response;
            }

            // Build minimal question-scoped context and log initial audit entry in parallel
            Task<AuditWriteResult> auditTask = _auditLogger.LogQueryAsync(
                userIdentifier, accessLevel.ToString(), request.Question,
                isValid: true, securityAlert: false);
            Task<string> promptTask = _contextBuilder.BuildSystemPromptAsync(accessLevel);
            Task<(string Context, string[] SharedCategories)> contextTask =
                _contextBuilder.BuildContextAsync(accessLevel, request.Question, authenticatedUserId);

            await Task.WhenAll(auditTask, promptTask, contextTask);

            AuditWriteResult auditResult = auditTask.Result;
            response.AuditLogged = auditResult.Logged;
            response.AuditWarning = auditResult.Warning;

            string systemPrompt = promptTask.Result;
            var (context, sharedCategories) = contextTask.Result;
            response.SharedContextCategories = sharedCategories;

            // Call AI service and sanitize response for access level
            var (aiResponse, tokenCount) = await _aiService.GenerateResponseAsync(
                request.Question,
                systemPrompt,
                context,
                request.ConversationHistory);

            string sanitizedResponse = _securityPolicy.SanitizeResponseForAccessLevel(aiResponse, accessLevel);
            response.Answer = sanitizedResponse;

            await _auditLogger.LogResponseAsync(auditResult.AuditId, userIdentifier, sanitizedResponse, tokenCount, success: true);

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
