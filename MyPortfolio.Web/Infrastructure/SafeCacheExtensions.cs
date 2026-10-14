using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;

namespace MyPortfolio.Web.Infrastructure
{
    public static class SafeCacheExtensions
    {
        public static async Task<string?> SafeGetStringAsync(
            this IDistributedCache cache,
            string key,
            ILogger? logger = null,
            CancellationToken token = default)
        {
            try
            {
                return await cache.GetStringAsync(key, token);
            }
            catch (Exception ex)
            {
                logger?.LogWarning(ex, "Distributed cache read failed for key: {CacheKey}. Falling back gracefully.", key);
                return null;
            }
        }

        public static async Task SafeSetStringAsync(
            this IDistributedCache cache,
            string key,
            string value,
            DistributedCacheEntryOptions options,
            ILogger? logger = null,
            CancellationToken token = default)
        {
            try
            {
                await cache.SetStringAsync(key, value, options, token);
            }
            catch (Exception ex)
            {
                logger?.LogWarning(ex, "Distributed cache write failed for key: {CacheKey}.", key);
            }
        }

        public static async Task SafeRemoveAsync(
            this IDistributedCache cache,
            string key,
            ILogger? logger = null,
            CancellationToken token = default)
        {
            try
            {
                await cache.RemoveAsync(key, token);
            }
            catch (Exception ex)
            {
                logger?.LogWarning(ex, "Distributed cache remove failed for key: {CacheKey}.", key);
            }
        }
    }
}
