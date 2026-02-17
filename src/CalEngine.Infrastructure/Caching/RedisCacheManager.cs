using System.Text.Json;
using CalEngine.Domain.Interfaces;
using Microsoft.Extensions.Caching.Distributed;

namespace CalEngine.Infrastructure.Caching;

public class RedisCacheManager : ICacheManager
{
    private readonly IDistributedCache _cache;
    private readonly TimeSpan _defaultExpiration = TimeSpan.FromMinutes(60);

    public RedisCacheManager(IDistributedCache cache)
    {
        _cache = cache;
    }

    public async Task<T?> GetAsync<T>(string key) where T : class
    {
        var data = await _cache.GetStringAsync(key);
        return data is null ? null : JsonSerializer.Deserialize<T>(data);
    }

    public async Task SetAsync<T>(string key, T value, TimeSpan? expiration = null) where T : class
    {
        var options = new DistributedCacheEntryOptions
        {
            AbsoluteExpirationRelativeToNow = expiration ?? _defaultExpiration
        };
        var json = JsonSerializer.Serialize(value);
        await _cache.SetStringAsync(key, json, options);
    }

    public async Task RemoveAsync(string key) =>
        await _cache.RemoveAsync(key);

    public async Task<bool> ExistsAsync(string key) =>
        await _cache.GetStringAsync(key) is not null;
}
