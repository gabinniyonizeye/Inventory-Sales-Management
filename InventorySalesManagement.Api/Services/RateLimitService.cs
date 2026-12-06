namespace InventorySalesManagement.Api.Services;

/// <summary>
/// Rate limiting service to prevent abuse of the AI assistant
/// </summary>
public interface IRateLimitService
{
    bool IsRequestAllowed(string userId, int maxRequests, int windowMinutes = 1);
    void RecordRequest(string userId);
    void ResetUserLimit(string userId);
}

public class RateLimitService : IRateLimitService
{
    private readonly object _lockObject = new();

    // Store requests per user: userId -> list of timestamps
    private readonly Dictionary<string, Queue<DateTime>> _userRequests = new();

    public bool IsRequestAllowed(string userId, int maxRequests, int windowMinutes = 1)
    {
        lock (_lockObject)
        {
            if (!_userRequests.ContainsKey(userId))
            {
                _userRequests[userId] = new Queue<DateTime>();
            }

            var queue = _userRequests[userId];
            var cutoffTime = DateTime.UtcNow.AddMinutes(-windowMinutes);

            // Remove old requests outside the window
            while (queue.Count > 0 && queue.Peek() < cutoffTime)
            {
                queue.Dequeue();
            }

            // Check if within limit
            return queue.Count < maxRequests;
        }
    }

    public void RecordRequest(string userId)
    {
        lock (_lockObject)
        {
            if (!_userRequests.ContainsKey(userId))
            {
                _userRequests[userId] = new Queue<DateTime>();
            }

            _userRequests[userId].Enqueue(DateTime.UtcNow);
        }
    }

    public void ResetUserLimit(string userId)
    {
        lock (_lockObject)
        {
            _userRequests.Remove(userId);
        }
    }
}
