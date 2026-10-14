using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;

namespace MyPortfolio.Web.Infrastructure
{
    public enum CircuitState
    {
        Closed,
        Open,
        HalfOpen
    }

    public class CacheCircuitBreaker
    {
        private readonly int _failureThreshold;
        private readonly TimeSpan _breakDuration;
        private int _consecutiveFailures;
        private long _lastFailureTicks;
        private int _state;
        private readonly object _lock = new();

        public CacheCircuitBreaker(int failureThreshold = 3, TimeSpan? breakDuration = null)
        {
            _failureThreshold = failureThreshold > 0 ? failureThreshold : 3;
            _breakDuration = breakDuration ?? TimeSpan.FromSeconds(30);
            _state = (int)CircuitState.Closed;
        }

        public CircuitState State => (CircuitState)Volatile.Read(ref _state);
        public int ConsecutiveFailures => Volatile.Read(ref _consecutiveFailures);

        public bool CanExecute(ILogger? logger = null)
        {
            var currentState = (CircuitState)Volatile.Read(ref _state);
            if (currentState == CircuitState.Closed)
                return true;

            if (currentState == CircuitState.Open)
            {
                var lastFail = new DateTime(Volatile.Read(ref _lastFailureTicks), DateTimeKind.Utc);
                if (DateTime.UtcNow - lastFail >= _breakDuration)
                {
                    lock (_lock)
                    {
                        if (_state == (int)CircuitState.Open)
                        {
                            _state = (int)CircuitState.HalfOpen;
                            logger?.LogWarning("⚡ Cache Circuit Breaker: OPEN -> HALF-OPEN (testing cache service recovery).");
                            return true;
                        }
                    }
                }
                return false;
            }

            // HalfOpen allows probe execution
            return true;
        }

        public void RecordSuccess(ILogger? logger = null)
        {
            Interlocked.Exchange(ref _consecutiveFailures, 0);
            var currentState = (CircuitState)Volatile.Read(ref _state);

            if (currentState != CircuitState.Closed)
            {
                lock (_lock)
                {
                    if (_state != (int)CircuitState.Closed)
                    {
                        var previous = (CircuitState)_state;
                        _state = (int)CircuitState.Closed;
                        logger?.LogWarning("⚡ Cache Circuit Breaker: {Prev} -> CLOSED (cache service recovered).", previous);
                    }
                }
            }
        }

        public void RecordFailure(ILogger? logger = null)
        {
            var failures = Interlocked.Increment(ref _consecutiveFailures);
            Volatile.Write(ref _lastFailureTicks, DateTime.UtcNow.Ticks);

            var currentState = (CircuitState)Volatile.Read(ref _state);
            if (currentState == CircuitState.HalfOpen)
            {
                lock (_lock)
                {
                    _state = (int)CircuitState.Open;
                    logger?.LogWarning("⚡ Cache Circuit Breaker: HALF-OPEN -> OPEN (probe failed, breaking for {Duration}s).", _breakDuration.TotalSeconds);
                }
            }
            else if (currentState == CircuitState.Closed && failures >= _failureThreshold)
            {
                lock (_lock)
                {
                    if (_state == (int)CircuitState.Closed)
                    {
                        _state = (int)CircuitState.Open;
                        logger?.LogWarning("⚡ Cache Circuit Breaker: CLOSED -> OPEN (tripped after {Threshold} consecutive failures, breaking for {Duration}s).", _failureThreshold, _breakDuration.TotalSeconds);
                    }
                }
            }
        }

        public void Reset()
        {
            lock (_lock)
            {
                Interlocked.Exchange(ref _consecutiveFailures, 0);
                Volatile.Write(ref _lastFailureTicks, 0);
                Volatile.Write(ref _state, (int)CircuitState.Closed);
            }
        }
    }

    public static class SafeCacheExtensions
    {
        public static CacheCircuitBreaker CircuitBreaker { get; } = new CacheCircuitBreaker(failureThreshold: 3, breakDuration: TimeSpan.FromSeconds(30));

        public static async Task<string?> SafeGetStringAsync(
            this IDistributedCache cache,
            string key,
            ILogger? logger = null,
            CancellationToken token = default)
        {
            if (!CircuitBreaker.CanExecute(logger))
            {
                return null;
            }

            try
            {
                var result = await cache.GetStringAsync(key, token);
                CircuitBreaker.RecordSuccess(logger);
                return result;
            }
            catch (Exception ex)
            {
                CircuitBreaker.RecordFailure(logger);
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
            if (!CircuitBreaker.CanExecute(logger))
            {
                return;
            }

            try
            {
                await cache.SetStringAsync(key, value, options, token);
                CircuitBreaker.RecordSuccess(logger);
            }
            catch (Exception ex)
            {
                CircuitBreaker.RecordFailure(logger);
                logger?.LogWarning(ex, "Distributed cache write failed for key: {CacheKey}.", key);
            }
        }

        public static async Task SafeRemoveAsync(
            this IDistributedCache cache,
            string key,
            ILogger? logger = null,
            CancellationToken token = default)
        {
            if (!CircuitBreaker.CanExecute(logger))
            {
                return;
            }

            try
            {
                await cache.RemoveAsync(key, token);
                CircuitBreaker.RecordSuccess(logger);
            }
            catch (Exception ex)
            {
                CircuitBreaker.RecordFailure(logger);
                logger?.LogWarning(ex, "Distributed cache remove failed for key: {CacheKey}.", key);
            }
        }

        public static async Task<long> GetHomeProjectsVersionAsync(
            this IDistributedCache cache,
            ILogger? logger = null,
            CancellationToken token = default)
        {
            var str = await cache.SafeGetStringAsync(CacheKeys.HomeProjectsVersionKey, logger, token);
            if (long.TryParse(str, out var v) && v > 0)
                return v;
            return 1;
        }

        public static async Task IncrementHomeProjectsVersionAsync(
            this IDistributedCache cache,
            ILogger? logger = null,
            CancellationToken token = default)
        {
            var current = await cache.GetHomeProjectsVersionAsync(logger, token);
            var next = current + 1;
            await cache.SafeSetStringAsync(
                CacheKeys.HomeProjectsVersionKey,
                next.ToString(),
                new DistributedCacheEntryOptions
                {
                    AbsoluteExpirationRelativeToNow = TimeSpan.FromDays(30)
                },
                logger,
                token);
        }
    }
}
