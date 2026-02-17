using System.Collections.Concurrent;
using System.Text.Json;
using CalEngine.Domain.Interfaces;

namespace CalEngine.Infrastructure.Caching;

public class InMemoryCacheManager : ICacheManager
{
    private readonly ConcurrentDictionary<string, (string Json, DateTime Expiry)> _store = new();

    public Task<T?> GetAsync<T>(string key) where T : class
    {
        if (!_store.TryGetValue(key, out var entry)) return Task.FromResult<T?>(null);
        if (entry.Expiry < DateTime.UtcNow)
        {
            _store.TryRemove(key, out _);
            return Task.FromResult<T?>(null);
        }
        return Task.FromResult(JsonSerializer.Deserialize<T>(entry.Json));
    }

    public Task SetAsync<T>(string key, T value, TimeSpan? expiration = null) where T : class
    {
        var json = JsonSerializer.Serialize(value);
        var expiry = DateTime.UtcNow.Add(expiration ?? TimeSpan.FromMinutes(60));
        _store[key] = (json, expiry);
        return Task.CompletedTask;
    }

    public Task RemoveAsync(string key) { _store.TryRemove(key, out _); return Task.CompletedTask; }

    public Task<bool> ExistsAsync(string key)
    {
        if (!_store.TryGetValue(key, out var entry)) return Task.FromResult(false);
        if (entry.Expiry < DateTime.UtcNow) { _store.TryRemove(key, out _); return Task.FromResult(false); }
        return Task.FromResult(true);
    }
}
