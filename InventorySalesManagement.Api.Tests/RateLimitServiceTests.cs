using InventorySalesManagement.Api.Services;

namespace InventorySalesManagement.Api.Tests;

public class RateLimitServiceTests
{
    [Fact]
    public void TryAcquireRequest_BlocksRequestsAfterLimitIsReached()
    {
        var limiter = new RateLimitService();
        const string key = "test-login-key";

        for (int i = 0; i < 5; i++)
        {
            Assert.True(limiter.TryAcquireRequest(key, maxRequests: 5, windowMinutes: 1));
        }

        Assert.False(limiter.TryAcquireRequest(key, maxRequests: 5, windowMinutes: 1));

        limiter.ResetUserLimit(key);
        Assert.True(limiter.TryAcquireRequest(key, maxRequests: 5, windowMinutes: 1));
    }
}
