namespace InventorySalesManagement.Api.Models;

/// <summary>Request model for AI assistant question.</summary>
public class AiAssistantRequest
{
    public string Question { get; set; } = string.Empty;
    public string? ConversationHistory { get; set; }
}

/// <summary>Response model from AI assistant.</summary>
public class AiAssistantResponse
{
    public string Question { get; set; } = string.Empty;
    public string Answer { get; set; } = string.Empty;
    public string AccessLevel { get; set; } = string.Empty;
    public bool Blocked { get; set; }
    public bool RateLimited { get; set; }
    public bool SecurityAlert { get; set; }
    public bool AuditLogged { get; set; }
    public string? AuditWarning { get; set; }
    public string[] SharedContextCategories { get; set; } = Array.Empty<string>();
    public string Provider { get; set; } = string.Empty;
    public DateTime ProcessedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>Chat message for multi-turn conversation.</summary>
public class ChatMessage
{
    public string Role { get; set; } = string.Empty; // "user" or "assistant"
    public string Content { get; set; } = string.Empty;
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;
}
