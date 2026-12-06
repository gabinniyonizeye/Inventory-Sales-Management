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
/// </summary>
public class GeminiAiService : IAiService
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<GeminiAiService> _logger;
    private readonly GeminiSettings _settings;
    private const string GeminiApiUrl = "https://generativelanguage.googleapis.com/v1beta/models";

    public bool IsEnabled => _settings.Enabled;
    public string ProviderName => "Gemini";

    public GeminiAiService(
        IHttpClientFactory httpClientFactory,
        IOptions<GeminiSettings> settings,
        ILogger<GeminiAiService> logger)
    {
        _httpClientFactory = httpClientFactory;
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
            return ("AI assistant is currently disabled.", 0);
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
            string? lastErrorContent = null;
            System.Net.HttpStatusCode lastStatusCode = System.Net.HttpStatusCode.InternalServerError;

            foreach (string model in modelsToTry)
            {
                string url = $"{GeminiApiUrl}/{Uri.EscapeDataString(model)}:generateContent?key={Uri.EscapeDataString(_settings.ApiKey)}";
                using var content = new StringContent(payloadJson, Encoding.UTF8, "application/json");
                var attempt = await client.PostAsync(url, content);

                if (attempt.IsSuccessStatusCode)
                {
                    response = attempt;
                    break;
                }

                lastStatusCode = attempt.StatusCode;
                lastErrorContent = await attempt.Content.ReadAsStringAsync();
                _logger.LogWarning("Gemini API model {Model} returned {StatusCode}: {Content}", model, lastStatusCode, lastErrorContent);
                attempt.Dispose();

                bool shouldRetryFallback = lastStatusCode is System.Net.HttpStatusCode.ServiceUnavailable
                    or System.Net.HttpStatusCode.TooManyRequests
                    or System.Net.HttpStatusCode.NotFound;

                if (!shouldRetryFallback)
                {
                    break;
                }
            }

            if (response == null)
            {
                _logger.LogError("Gemini API error: {StatusCode} - {Content}", lastStatusCode, lastErrorContent);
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
        catch (TaskCanceledException ex)
        {
            _logger.LogError(ex, "Gemini API request timed out.");
            return ("The AI service took too long to respond. Please try again.", 0);
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "HTTP error calling Gemini API.");
            return ("Network error communicating with the AI service.", 0);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error in Gemini AI service.");
            return ("An unexpected error occurred while generating the response.", 0);
        }
    }
}

/// <summary>
/// Context-grounded fallback AI Service used when Gemini API key is not configured.
/// Strictly answers using ONLY the role-filtered context passed from Layer 3 (never leaks cross-role data).
/// </summary>
public class MockAiService : IAiService
{
    private readonly ILogger<MockAiService> _logger;

    public bool IsEnabled => true;
    public string ProviderName => "Mock";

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
        _logger.LogInformation("MockAiService responding using role-filtered context for query: {Query}", userQuery);

        string q = userQuery.Trim();
        var sb = new StringBuilder();

        if (q.Contains("help", StringComparison.OrdinalIgnoreCase) ||
            q.Contains("what can you do", StringComparison.OrdinalIgnoreCase) ||
            q.Contains("hello", StringComparison.OrdinalIgnoreCase) ||
            q.Contains("hi", StringComparison.OrdinalIgnoreCase))
        {
            sb.AppendLine("Hello! I am the Inventory & Sales Management Assistant (running in local mode without a live Gemini API key).");
            sb.AppendLine("Here is the authorized information currently available for your access level:");
            sb.AppendLine();
            sb.AppendLine(Truncate(context, 1400));
            return Task.FromResult((sb.ToString().Trim(), 0));
        }

        // Return relevant lines from the already role-filtered context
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
            sb.AppendLine("Based on the authorized data available for your role:");
            foreach (string line in matchedLines)
            {
                sb.AppendLine(line.TrimEnd());
            }
        }
        else
        {
            sb.AppendLine("Here is the authorized summary available for your access level:");
            sb.AppendLine(Truncate(context, 1400));
        }

        sb.AppendLine();
        sb.Append("(Local fallback mode — set Gemini:ApiKey via user-secrets to enable full Gemini AI responses.)");

        return Task.FromResult((sb.ToString().Trim(), 0));
    }

    private static string Truncate(string text, int maxLength)
    {
        if (string.IsNullOrEmpty(text) || text.Length <= maxLength)
        {
            return text;
        }

        return text[..maxLength] + "\n... (truncated)";
    }
}
