namespace InventorySalesManagement.Api.Services;

/// <summary>
/// Rate limiting service to prevent abuse of the AI assistant
/// </summary>
public interface IRateLimitService
{
    bool TryAcquireRequest(string userId, int maxRequests, int windowMinutes = 1);
    void ResetUserLimit(string userId);
    void ResetAll();
}

public class RateLimitService : IRateLimitService
{
    private readonly object _lockObject = new();

    // Store requests per user: userId -> list of timestamps
    private readonly Dictionary<string, Queue<DateTime>> _userRequests = new();

    public bool TryAcquireRequest(string userId, int maxRequests, int windowMinutes = 1)
    {
        lock (_lockObject)
        {
            if (!_userRequests.ContainsKey(userId))
            {
                _userRequests[userId] = new Queue<DateTime>();
            }

            var queue = _userRequests[userId];
            var now = DateTime.UtcNow;
            var cutoffTime = now.AddMinutes(-windowMinutes);

            // Remove old requests outside the window
            while (queue.Count > 0 && queue.Peek() < cutoffTime)
            {
                queue.Dequeue();
            }

            // Check and record while holding the same lock so parallel requests
            // cannot all pass the limit before any request is recorded.
            if (queue.Count >= maxRequests) return false;
            queue.Enqueue(now);
            return true;
        }
    }

    public void ResetUserLimit(string userId)
    {
        lock (_lockObject)
        {
            _userRequests.Remove(userId);
        }
    }

    public void ResetAll()
    {
        lock (_lockObject)
        {
            _userRequests.Clear();
        }
    }
}
