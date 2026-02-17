using CalEngine.Domain.Interfaces;

namespace CalEngine.Infrastructure.Caching;

public class CacheManagerService
{
    private readonly ICacheManager _primary;
    private readonly ICacheManager _fallback;

    public CacheManagerService(ICacheManager primary)
    {
        _primary = primary;
        _fallback = new InMemoryCacheManager();
    }

    public async Task<T?> GetOrComputeAsync<T>(string key, Func<Task<T>> compute, TimeSpan? ttl = null) where T : class
    {
        try
        {
            var cached = await _primary.GetAsync<T>(key);
            if (cached is not null) return cached;
        }
        catch
        {
            var cached = await _fallback.GetAsync<T>(key);
            if (cached is not null) return cached;
        }

        var value = await compute();
        try { await _primary.SetAsync(key, value, ttl); }
        catch { await _fallback.SetAsync(key, value, ttl); }
        return value;
    }

    public async Task InvalidateByPatternAsync(string pattern)
    {
        // Pattern-based invalidation not available in IDistributedCache, clear fallback
        await _fallback.RemoveAsync(pattern);
    }

    public async Task SetAsync<T>(string key, T value, TimeSpan? ttl = null) where T : class
    {
        try { await _primary.SetAsync(key, value, ttl); }
        catch { await _fallback.SetAsync(key, value, ttl); }
    }

    public async Task<T?> GetAsync<T>(string key) where T : class
    {
        try { return await _primary.GetAsync<T>(key); }
        catch { return await _fallback.GetAsync<T>(key); }
    }

    public static string GenerateKey(params object[] parts) =>
        string.Join(":", parts.Select(p => p?.ToString() ?? "null"));
}
