using System.ComponentModel.DataAnnotations;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.Options;

namespace OrderFlow.Api.Infrastructure;

/// <summary>Cache settings, bound from the "Cache" configuration section.</summary>
public sealed class CacheOptions
{
    public const string SectionName = "Cache";

    /// <summary>Prefix for every Redis key, so several apps (or test runs) can share one Redis.</summary>
    [Required]
    public string InstanceName { get; set; } = "orderflow:";

    /// <summary>How long a product read stays in Redis.</summary>
    [Range(1, 3600)]
    public int ProductSeconds { get; set; } = 60;

    /// <summary>
    /// How long a product read stays in this process's memory. Kept short because with several API
    /// instances, an invalidation reaches the other instances' memory only when this expires.
    /// </summary>
    [Range(1, 3600)]
    public int LocalSeconds { get; set; } = 10;
}

/// <summary>
/// Cache-aside for product reads (ADR-005): memory first, then Redis, then MySQL.
/// Every entry is tagged, and any product change removes the whole tag. Product writes are
/// rare, so dropping every cached product page is simpler and safer than tracking exactly
/// which list pages contain the changed product.
/// </summary>
public sealed class ProductCache(HybridCache cache, IOptions<CacheOptions> options)
{
    public const string Tag = "products";

    private readonly HybridCacheEntryOptions _entryOptions = new()
    {
        Expiration = TimeSpan.FromSeconds(options.Value.ProductSeconds),
        LocalCacheExpiration = TimeSpan.FromSeconds(Math.Min(options.Value.LocalSeconds, options.Value.ProductSeconds)),
    };

    private static readonly string[] Tags = [Tag];

    /// <summary>
    /// Returns the cached value, or runs <paramref name="load"/> once and caches the result.
    /// Concurrent misses for the same key share one call to <paramref name="load"/> (no stampede).
    /// </summary>
    public ValueTask<T> GetOrLoadAsync<T>(string key, Func<CancellationToken, ValueTask<T>> load, CancellationToken ct) =>
        cache.GetOrCreateAsync(key, load, _entryOptions, Tags, ct);

    public ValueTask InvalidateAsync(CancellationToken ct) => cache.RemoveByTagAsync(Tag, ct);
}
