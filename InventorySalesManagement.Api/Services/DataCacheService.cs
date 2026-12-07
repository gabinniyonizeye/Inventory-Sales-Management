using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Primitives;

namespace InventorySalesManagement.Api.Services;

public interface IDataCacheService
{
    Task<T> GetOrCreateAsync<T>(string key, TimeSpan ttl, Func<Task<T>> factory);
    void InvalidateAll();
}

/// <summary>
/// Thread-safe short-lived read cache with instant global invalidation on any inventory/sales mutation.
/// </summary>
public class DataCacheService : IDataCacheService
{
    private readonly IMemoryCache _cache;
    private readonly object _lock = new();
    private CancellationTokenSource _resetToken = new();

    public DataCacheService(IMemoryCache cache)
    {
        _cache = cache;
    }

    public async Task<T> GetOrCreateAsync<T>(string key, TimeSpan ttl, Func<Task<T>> factory)
    {
        if (_cache.TryGetValue(key, out T? existing) && existing is not null)
        {
            return existing;
        }

        T value = await factory();
        CancellationToken token;
        lock (_lock)
        {
            token = _resetToken.Token;
        }

        var options = new MemoryCacheEntryOptions
        {
            AbsoluteExpirationRelativeToNow = ttl
        };
        options.AddExpirationToken(new CancellationChangeToken(token));
        _cache.Set(key, value, options);
        return value;
    }

    public void InvalidateAll()
    {
        CancellationTokenSource previous;
        lock (_lock)
        {
            previous = _resetToken;
            _resetToken = new CancellationTokenSource();
        }
        previous.Cancel();
        previous.Dispose();
    }
}
