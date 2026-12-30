using System.Collections.Concurrent;
using Microsoft.Extensions.Caching.Distributed;

namespace Amichiamoci.Tests.Support;

/// <summary>Keeps cache entries in memory, records their lifetime and can simulate an outage.</summary>
public sealed class FakeRedis : IDistributedCache
{
    public ConcurrentDictionary<string, (byte[] Value, TimeSpan? Lifetime)> Entries { get; } = new();

    public bool Unreachable { get; set; }

    public byte[]? Get(string key)
    {
        ObjectDisposedException.ThrowIf(Unreachable, this);
        return Entries.TryGetValue(key, out var entry) ? entry.Value : null;
    }

    public Task<byte[]?> GetAsync(string key, CancellationToken token = default) => Task.FromResult(Get(key));

    public void Set(string key, byte[] value, DistributedCacheEntryOptions options)
    {
        ObjectDisposedException.ThrowIf(Unreachable, this);
        Entries[key] = (value, options.AbsoluteExpirationRelativeToNow);
    }

    public Task SetAsync(string key, byte[] value, DistributedCacheEntryOptions options, CancellationToken token = default)
    {
        Set(key, value, options);
        return Task.CompletedTask;
    }

    public void Refresh(string key)
    {
    }

    public Task RefreshAsync(string key, CancellationToken token = default) => Task.CompletedTask;

    public void Remove(string key) => Entries.TryRemove(key, out _);

    public Task RemoveAsync(string key, CancellationToken token = default)
    {
        Remove(key);
        return Task.CompletedTask;
    }
}
