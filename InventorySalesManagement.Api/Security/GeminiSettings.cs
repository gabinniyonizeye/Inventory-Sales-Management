namespace InventorySalesManagement.Api.Security;

/// <summary>
/// Configuration settings for Gemini AI API.
/// Store ApiKey in dotnet user-secrets or environment variable GEMINI__APIKEY; never commit it.
/// </summary>
public class GeminiSettings
{
    /// <summary>Gemini API key (keep out of source control)</summary>
    public string ApiKey { get; set; } = string.Empty;

    /// <summary>Primary Gemini model name (default: gemini-3.5-flash-lite)</summary>
    public string Model { get; set; } = "gemini-3.5-flash-lite";

    /// <summary>Optional fallback Gemini model used if the primary model is unavailable or overloaded</summary>
    public string FallbackModel { get; set; } = "gemini-3.8-flash";

    /// <summary>Maximum response token length</summary>
    public int MaxTokens { get; set; } = 512;

    /// <summary>Temperature for response creativity (0-1)</summary>
    public float Temperature { get; set; } = 0.4f;

    /// <summary>Enable AI assistant feature</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>Number of requests allowed per minute per user or guest IP</summary>
    public int RateLimitPerMinute { get; set; } = 20;
}
