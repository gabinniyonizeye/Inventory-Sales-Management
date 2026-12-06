using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using InventorySalesManagement.Api.Security;
using Microsoft.Extensions.Options;

namespace InventorySalesManagement.Api.Services;

/// <summary>
/// Interface for AI response generation.
/// </summary>
public interface IAiService
{
    Task<(string response, int tokenCount)> GenerateResponseAsync(
        string userQuery,
        string systemPrompt,
        string context,
        string? conversationHistory = null);

    bool IsEnabled { get; }
    string ProviderName { get; }
}

internal sealed class GeminiContent
{
    [JsonPropertyName("parts")]
    public GeminiPart[] Parts { get; set; } = Array.Empty<GeminiPart>();

    [JsonPropertyName("role")]
    public string Role { get; set; } = "user";
}

internal sealed class GeminiPart
{
    [JsonPropertyName("text")]
    public string Text { get; set; } = string.Empty;
}

internal sealed class GeminiGenerateContentRequest
{
    [JsonPropertyName("contents")]
    public GeminiContent[] Contents { get; set; } = Array.Empty<GeminiContent>();

    [JsonPropertyName("systemInstruction")]
    public GeminiSystemInstruction? SystemInstruction { get; set; }

    [JsonPropertyName("generationConfig")]
    public GeminiGenerationConfig? GenerationConfig { get; set; }
}

internal sealed class GeminiSystemInstruction
{
    [JsonPropertyName("parts")]
    public GeminiPart[] Parts { get; set; } = Array.Empty<GeminiPart>();
}

internal sealed class GeminiGenerationConfig
{
    [JsonPropertyName("temperature")]
    public float? Temperature { get; set; }

    [JsonPropertyName("maxOutputTokens")]
    public int? MaxOutputTokens { get; set; }
}

internal sealed class GeminiGenerateContentResponse
{
    [JsonPropertyName("candidates")]
    public GeminiCandidate[] Candidates { get; set; } = Array.Empty<GeminiCandidate>();

    [JsonPropertyName("usageMetadata")]
    public GeminiUsageMetadata? UsageMetadata { get; set; }
}

internal sealed class GeminiCandidate
{
    [JsonPropertyName("content")]
    public GeminiContent Content { get; set; } = new();

    [JsonPropertyName("finishReason")]
    public string FinishReason { get; set; } = string.Empty;
}

internal sealed class GeminiUsageMetadata
{
    [JsonPropertyName("promptTokenCount")]
    public int PromptTokenCount { get; set; }

    [JsonPropertyName("candidatesTokenCount")]
    public int CandidatesTokenCount { get; set; }

    [JsonPropertyName("totalTokenCount")]
    public int TotalTokenCount { get; set; }
}

/// <summary>
/// Gemini AI implementation using Google's Generative Language API.
/// Authenticates via the x-goog-api-key HTTP header so the API key never appears in URLs or logs.
/// </summary>
public class GeminiAiService : IAiService
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IAiSecurityPolicy _securityPolicy;
    private readonly ILogger<GeminiAiService> _logger;
    private readonly GeminiSettings _settings;
    private const string GeminiApiUrl = "https://generativelanguage.googleapis.com/v1beta/models";

    public bool IsEnabled => _settings.Enabled;
    public string ProviderName => "Gemini";

    public GeminiAiService(
        IHttpClientFactory httpClientFactory,
        IAiSecurityPolicy securityPolicy,
        IOptions<GeminiSettings> settings,
        ILogger<GeminiAiService> logger)
    {
        _httpClientFactory = httpClientFactory;
        _securityPolicy = securityPolicy;
        _settings = settings.Value;
        _logger = logger;
    }

    public async Task<(string response, int tokenCount)> GenerateResponseAsync(
        string userQuery,
        string systemPrompt,
        string context,
        string? conversationHistory = null)
    {
        if (!IsEnabled)
        {
            return ("The AI assistant is currently disabled by administrator configuration.", 0);
        }

        if (string.IsNullOrWhiteSpace(_settings.ApiKey))
        {
            _logger.LogWarning("Gemini API key is not configured.");
            return ("AI service is not properly configured.", 0);
        }

        try
        {
            var client = _httpClientFactory.CreateClient();
            client.Timeout = TimeSpan.FromSeconds(30);

            var userPromptBuilder = new StringBuilder();
            userPromptBuilder.AppendLine("VERIFIED AUTHORIZED CONTEXT:");
            userPromptBuilder.AppendLine(context);

            if (!string.IsNullOrWhiteSpace(conversationHistory))
            {
                string trimmedHistory = conversationHistory.Length > 2000
                    ? conversationHistory[^2000..]
                    : conversationHistory;
                userPromptBuilder.AppendLine();
                userPromptBuilder.AppendLine("RECENT CONVERSATION:");
                userPromptBuilder.AppendLine(trimmedHistory);
            }

            userPromptBuilder.AppendLine();
            userPromptBuilder.AppendLine($"USER QUESTION: {userQuery}");

            var request = new GeminiGenerateContentRequest
            {
                SystemInstruction = new GeminiSystemInstruction
                {
                    Parts = new[] { new GeminiPart { Text = systemPrompt } }
                },
                Contents = new[]
                {
                    new GeminiContent
                    {
                        Role = "user",
                        Parts = new[] { new GeminiPart { Text = userPromptBuilder.ToString() } }
                    }
                },
                GenerationConfig = new GeminiGenerationConfig
                {
                    Temperature = _settings.Temperature,
                    MaxOutputTokens = _settings.MaxTokens
                }
            };

            string primaryModel = string.IsNullOrWhiteSpace(_settings.Model) ? "gemini-3.5-flash-lite" : _settings.Model.Trim();
            string? fallbackModel = string.IsNullOrWhiteSpace(_settings.FallbackModel) ? null : _settings.FallbackModel.Trim();
            string payloadJson = JsonSerializer.Serialize(request);

            var modelsToTry = new List<string> { primaryModel };
            if (!string.IsNullOrEmpty(fallbackModel) && !fallbackModel.Equals(primaryModel, StringComparison.OrdinalIgnoreCase))
            {
                modelsToTry.Add(fallbackModel);
            }

            HttpResponseMessage? response = null;
            HttpStatusCode lastStatusCode = HttpStatusCode.InternalServerError;

            foreach (string model in modelsToTry)
            {
                string url = $"{GeminiApiUrl}/{Uri.EscapeDataString(model)}:generateContent";
                using var httpRequest = new HttpRequestMessage(HttpMethod.Post, url)
                {
                    Content = new StringContent(payloadJson, Encoding.UTF8, "application/json")
                };
                httpRequest.Headers.Add("x-goog-api-key", _settings.ApiKey);

                var attempt = await client.SendAsync(httpRequest);
                if (attempt.IsSuccessStatusCode)
                {
                    response = attempt;
                    break;
                }

                lastStatusCode = attempt.StatusCode;
                string rawError = await attempt.Content.ReadAsStringAsync();
                string safeError = _securityPolicy.SanitizeForLogging(rawError);
                _logger.LogWarning("Gemini API model {Model} returned {StatusCode}: {Error}", model, (int)lastStatusCode, Truncate(safeError, 300));
                attempt.Dispose();

                bool shouldRetryFallback = lastStatusCode is HttpStatusCode.ServiceUnavailable
                    or HttpStatusCode.TooManyRequests
                    or HttpStatusCode.NotFound;

                if (!shouldRetryFallback)
                {
                    break;
                }
            }

            if (response == null)
            {
                _logger.LogError("Gemini API request failed with status {StatusCode}.", (int)lastStatusCode);
                return ("The AI service returned an error. Please try again shortly.", 0);
            }

            using (response)
            {
                string responseContent = await response.Content.ReadAsStringAsync();
                var geminiResponse = JsonSerializer.Deserialize<GeminiGenerateContentResponse>(responseContent);

                if (geminiResponse?.Candidates == null || geminiResponse.Candidates.Length == 0)
                {
                    _logger.LogWarning("Gemini API returned no candidates.");
                    return ("Unable to generate a response at this time.", 0);
                }

                string responseText = string.Join(
                    "\n",
                    geminiResponse.Candidates
                        .SelectMany(c => c.Content.Parts)
                        .Select(p => p.Text)
                        .Where(t => !string.IsNullOrWhiteSpace(t)));

                int tokenCount = geminiResponse.UsageMetadata?.TotalTokenCount ?? 0;
                return (string.IsNullOrWhiteSpace(responseText) ? "No response generated." : responseText, tokenCount);
            }
        }
        catch (TaskCanceledException)
        {
            _logger.LogError("Gemini API request timed out.");
            return ("The AI service took too long to respond. Please try again.", 0);
        }
        catch (HttpRequestException)
        {
            _logger.LogError("Network error communicating with Gemini API.");
            return ("Network error communicating with the AI service.", 0);
        }
        catch (Exception)
        {
            _logger.LogError("Unexpected error in Gemini AI service.");
            return ("An unexpected error occurred while generating the response.", 0);
        }
    }

    private static string Truncate(string text, int maxLength)
        => string.IsNullOrEmpty(text) || text.Length <= maxLength ? text : text[..maxLength];
}

/// <summary>
/// Context-grounded fallback service used when Gemini is enabled but no API key is configured.
/// Never logs raw user query text and strictly answers from the minimal role-filtered context.
/// </summary>
public class MockAiService : IAiService
{
    private readonly ILogger<MockAiService> _logger;

    public bool IsEnabled => true;
    public string ProviderName => "LocalFallback";

    public MockAiService(ILogger<MockAiService> logger)
    {
        _logger = logger;
    }

    public Task<(string response, int tokenCount)> GenerateResponseAsync(
        string userQuery,
        string systemPrompt,
        string context,
        string? conversationHistory = null)
    {
        _logger.LogInformation("LocalFallback AI responding using minimal role-filtered context.");

        string q = userQuery.Trim();
        var sb = new StringBuilder();

        if (context.StartsWith("NO DATABASE DATA SHARED", StringComparison.OrdinalIgnoreCase))
        {
            sb.AppendLine("Hi! I'm the Inventory & Sales Assistant (local mode — Gemini API key not set).");
            sb.AppendLine("Ask me about your authorized topics such as stock levels, low-stock alerts, active supplier names, or sales.");
            return Task.FromResult((sb.ToString().Trim(), 0));
        }

        string[] lines = context.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        string[] keywords = q.Split(new[] { ' ', '?', '.', ',', '!' }, StringSplitOptions.RemoveEmptyEntries)
            .Where(w => w.Length >= 3)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        var matchedLines = lines
            .Where(line => keywords.Any(k => line.Contains(k, StringComparison.OrdinalIgnoreCase)))
            .Take(20)
            .ToList();

        if (matchedLines.Count > 0)
        {
            sb.AppendLine("Based on your authorized data:");
            foreach (string line in matchedLines)
            {
                sb.AppendLine(line.TrimEnd());
            }
        }
        else
        {
            sb.AppendLine("Here is the authorized summary for your request:");
            sb.AppendLine(context.Length > 1400 ? context[..1400] + "\n... (truncated)" : context);
        }

        return Task.FromResult((sb.ToString().Trim(), 0));
    }
}

/// <summary>
/// Registered when Gemini:Enabled is explicitly set to false.
/// </summary>
public class DisabledAiService : IAiService
{
    public bool IsEnabled => false;
    public string ProviderName => "Disabled";

    public Task<(string response, int tokenCount)> GenerateResponseAsync(
        string userQuery,
        string systemPrompt,
        string context,
        string? conversationHistory = null)
    {
        return Task.FromResult((
            "The AI assistant is currently disabled by administrator configuration.",
            0));
    }
}
