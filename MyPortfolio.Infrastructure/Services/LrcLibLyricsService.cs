using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Caching.Distributed;
using MyPortfolio.Core.Interfaces;
using MyPortfolio.Core.Models;

namespace MyPortfolio.Infrastructure.Services
{
    public class LrcLibLyricsService : ILyricsService
    {
        private readonly HttpClient _httpClient;
        private readonly ILogger<LrcLibLyricsService> _logger;
        private readonly IDistributedCache? _cache;

        private const string EmptyLyricsSentinel = "__EMPTY__";
        private static readonly TimeSpan SuccessCacheDuration = TimeSpan.FromDays(7);
        private static readonly TimeSpan EmptyCacheDuration = TimeSpan.FromMinutes(30);

        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            PropertyNameCaseInsensitive = true
        };

        public LrcLibLyricsService(
            HttpClient httpClient,
            ILogger<LrcLibLyricsService> logger,
            IDistributedCache? cache = null)
        {
            _httpClient = httpClient;
            _logger = logger;
            _cache = cache;

            if (_httpClient.BaseAddress == null)
            {
                _httpClient.BaseAddress = new Uri("https://lrclib.net/api/");
            }

            if (!_httpClient.DefaultRequestHeaders.Contains("User-Agent"))
            {
                _httpClient.DefaultRequestHeaders.Add("User-Agent", "MyPortfolio/2.0 (https://github.com/voy32103-code/MyPortfolio)");
            }
        }

        public async Task<LyricsResult?> GetLyricsAsync(string trackName, string? artistName, CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(trackName)) return null;

            var cacheKey = $"lyrics:{trackName.Trim().ToLowerInvariant()}:{artistName?.Trim().ToLowerInvariant() ?? "none"}";

            // 1. Kiểm tra Cache
            if (_cache != null)
            {
                try
                {
                    var cached = await _cache.GetStringAsync(cacheKey, cancellationToken);
                    if (!string.IsNullOrEmpty(cached))
                    {
                        if (cached == EmptyLyricsSentinel)
                        {
                            _logger.LogInformation("LRCLIB: Negative cache HIT (empty) for '{Track}' by '{Artist}'", trackName, artistName);
                            return null;
                        }

                        var cachedResult = JsonSerializer.Deserialize<LyricsResult>(cached, JsonOptions);
                        if (cachedResult != null)
                        {
                            _logger.LogInformation("LRCLIB: Cache HIT for '{Track}' by '{Artist}'", trackName, artistName);
                            return cachedResult;
                        }
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "LRCLIB: Failed to read from cache for key '{Key}'", cacheKey);
                }
            }

            try
            {
                // 2. Thử lấy chính xác theo track_name và artist_name
                var url = !string.IsNullOrWhiteSpace(artistName)
                    ? $"get?track_name={Uri.EscapeDataString(trackName.Trim())}&artist_name={Uri.EscapeDataString(artistName.Trim())}"
                    : $"get?track_name={Uri.EscapeDataString(trackName.Trim())}";

                var response = await _httpClient.GetAsync(url, cancellationToken);
                LyricsResult? foundResult = null;

                if (response.IsSuccessStatusCode)
                {
                    var result = await response.Content.ReadFromJsonAsync<LyricsResult>(JsonOptions, cancellationToken);
                    if (result != null && (!string.IsNullOrWhiteSpace(result.SyncedLyrics) || !string.IsNullOrWhiteSpace(result.PlainLyrics)))
                    {
                        _logger.LogInformation("LRCLIB: Found exact lyrics for '{Track}' by '{Artist}'", trackName, artistName);
                        foundResult = result;
                    }
                }

                // 3. Nếu không tìm thấy chính xác, fallback sang tìm kiếm tương đối
                if (foundResult == null)
                {
                    var searchQuery = string.IsNullOrWhiteSpace(artistName) ? trackName : $"{trackName} {artistName}";
                    var searchResults = await SearchLyricsAsync(searchQuery, cancellationToken);

                    // Ưu tiên bài có lời đồng bộ (syncedLyrics)
                    foundResult = searchResults.FirstOrDefault(r => !string.IsNullOrWhiteSpace(r.SyncedLyrics))
                                  ?? searchResults.FirstOrDefault(r => !string.IsNullOrWhiteSpace(r.PlainLyrics));
                }

                // 4. Cache kết quả: 7 ngày nếu thành công, 30 phút nếu rỗng/không tìm thấy
                if (_cache != null)
                {
                    try
                    {
                        if (foundResult != null)
                        {
                            var cacheOptions = new DistributedCacheEntryOptions
                            {
                                AbsoluteExpirationRelativeToNow = SuccessCacheDuration
                            };
                            await _cache.SetStringAsync(cacheKey, JsonSerializer.Serialize(foundResult, JsonOptions), cacheOptions, cancellationToken);
                        }
                        else
                        {
                            var emptyOptions = new DistributedCacheEntryOptions
                            {
                                AbsoluteExpirationRelativeToNow = EmptyCacheDuration
                            };
                            await _cache.SetStringAsync(cacheKey, EmptyLyricsSentinel, emptyOptions, cancellationToken);
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, "LRCLIB: Failed to write to cache for key '{Key}'", cacheKey);
                    }
                }

                return foundResult;
            }
            catch (Exception ex)
            {
                // Lỗi API/Network: không cache để có thể thử lại sau
                _logger.LogWarning(ex, "LRCLIB API call failed for '{Track}' by '{Artist}'", trackName, artistName);
                return null;
            }
        }

        public async Task<List<LyricsResult>> SearchLyricsAsync(string query, CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(query)) return new List<LyricsResult>();

            try
            {
                var url = $"search?q={Uri.EscapeDataString(query.Trim())}";
                var response = await _httpClient.GetAsync(url, cancellationToken);
                if (response.IsSuccessStatusCode)
                {
                    var list = await response.Content.ReadFromJsonAsync<List<LyricsResult>>(JsonOptions, cancellationToken);
                    return list ?? new List<LyricsResult>();
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "LRCLIB search API call failed for query '{Query}'", query);
            }

            return new List<LyricsResult>();
        }
    }
}
