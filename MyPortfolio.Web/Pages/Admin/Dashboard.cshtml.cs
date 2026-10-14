using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using MyPortfolio.Infrastructure.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using MyPortfolio.Web.Infrastructure;

namespace MyPortfolio.Web.Pages.Admin
{
    [Authorize(Policy = "OwnerOnly")]
    // Fix: XÓA [ResponseCache] ở class level — tương tự bug ở ProfileModel
    // Dashboard là trang admin, không nên cache response HTTP
    // Dùng Redis cache cho data thay thế
    public class DashboardModel : PageModel
    {
        private readonly ApplicationDbContext _context;
        private readonly IDistributedCache _cache;
        private readonly ILogger<DashboardModel> _logger;

        private const int TOP_SONGS_COUNT = 10;
        private const int CACHE_DURATION_MINUTES = 10;
        private const string CACHE_KEY = "admin_dashboard_stats_v2"; // bump version khi thay đổi schema
        private readonly IHttpClientFactory? _httpClientFactory;

        public DashboardModel(
            ApplicationDbContext context,
            IDistributedCache cache,
            ILogger<DashboardModel> logger,
            IHttpClientFactory? httpClientFactory = null)
        {
            _context = context;
            _cache = cache;
            _logger = logger;
            _httpClientFactory = httpClientFactory;
        }

        // --- DỮ LIỆU BÀI HÁT ---
        public string[] SongTitles { get; set; } = Array.Empty<string>();
        public int[] PlayCounts { get; set; } = Array.Empty<int>();
        public int TotalSongs { get; set; }
        public int TotalPlays { get; set; }

        // --- DỮ LIỆU ANALYTICS ---
        public int TotalDownloads { get; set; }
        public string ChartLabelsJson { get; set; } = "[]";
        public string DownloadDataJson { get; set; } = "[]";
        public List<LogItem> RecentLogs { get; set; } = new();

        public class LogItem
        {
            public string Action { get; set; } = string.Empty;
            public string IPAddress { get; set; } = string.Empty;
            public string DisplayIP { get; set; } = string.Empty;
            public string Location { get; set; } = string.Empty;
            public DateTime Time { get; set; }
        }

        public async Task OnGetAsync()
        {
            // =====================================================
            // 1. THỬ LẤY TOÀN BỘ STATS TỪ CACHE (An toàn với SafeGetStringAsync)
            // =====================================================
            var cachedData = await _cache.SafeGetStringAsync(CACHE_KEY, _logger);

            if (!string.IsNullOrEmpty(cachedData))
            {
                try
                {
                    var stats = JsonSerializer.Deserialize<DashboardStats>(cachedData);
                    if (stats != null)
                    {
                        ApplyStats(stats);
                        _logger.LogInformation("🟢 Dashboard: lấy từ Redis [{Key}]", CACHE_KEY);

                        // Analytics data (download/scan/chart) luôn lấy fresh — thay đổi liên tục
                        await LoadAnalyticsAsync();
                        return;
                    }
                }
                catch (JsonException ex)
                {
                    _logger.LogWarning("❌ Cache lỗi: {Msg}. Đang xóa...", ex.Message);
                    await _cache.SafeRemoveAsync(CACHE_KEY, _logger);
                }
            }

            // =====================================================
            // 2. CACHE MISS → QUERY DATABASE
            // Top Trending = tổng lượt nghe (PlayCount) mỗi project
            // =====================================================
            _logger.LogInformation("🔴 Dashboard: gọi DB [{Key}]", CACHE_KEY);

            TotalSongs = await _context.PortfolioItems.AsNoTracking().CountAsync();

            if (TotalSongs > 0)
            {
                // Tính tổng lượt nghe toàn bộ
                TotalPlays = await _context.PortfolioItems
                    .AsNoTracking()
                    .SumAsync(p => p.PlayCount);

                // Top Trending: sắp xếp theo PlayCount giảm dần
                var topSongs = await _context.PortfolioItems
                    .AsNoTracking()
                    .Where(p => p.PlayCount > 0) // Chỉ lấy bài có lượt nghe
                    .OrderByDescending(p => p.PlayCount)
                    .Take(TOP_SONGS_COUNT)
                    .Select(p => new { p.Title, p.PlayCount })
                    .ToListAsync();

                // Fallback nếu tất cả PlayCount = 0
                if (!topSongs.Any())
                {
                    topSongs = await _context.PortfolioItems
                        .AsNoTracking()
                        .OrderByDescending(p => p.CreatedDate)
                        .Take(TOP_SONGS_COUNT)
                        .Select(p => new { p.Title, p.PlayCount })
                        .ToListAsync();
                }

                SongTitles = topSongs.Select(s => s.Title ?? "Untitled").ToArray();
                PlayCounts = topSongs.Select(s => s.PlayCount).ToArray();
            }
            else
            {
                SongTitles = new[] { "Chưa có dữ liệu" };
                PlayCounts = new[] { 0 };
            }

            // Lưu song stats vào cache
            var statsToCache = new DashboardStats
            {
                Titles = SongTitles,
                Counts = PlayCounts,
                TotalSongs = TotalSongs,
                TotalPlays = TotalPlays
            };

            await _cache.SafeSetStringAsync(
                CACHE_KEY,
                JsonSerializer.Serialize(statsToCache),
                new DistributedCacheEntryOptions()
                    .SetAbsoluteExpiration(TimeSpan.FromMinutes(CACHE_DURATION_MINUTES)),
                _logger
            );

            // Analytics luôn lấy fresh (không cache vì thay đổi liên tục)
            await LoadAnalyticsAsync();
        }

        // =====================================================
        // LOAD ANALYTICS: CV Downloads, QR Scans, Chart, Logs
        // Tách riêng để dễ gọi lại sau khi dùng cache song stats
        // =====================================================
        private async Task LoadAnalyticsAsync()
        {
            TotalDownloads = await _context.DownloadLogs.CountAsync();

            // Biểu đồ 7 ngày qua
            var startDate = DateTime.UtcNow.AddDays(-6).Date;

            var downloads = await _context.DownloadLogs
                .Where(d => d.DownloadedAt >= startDate)
                .GroupBy(d => d.DownloadedAt.Date)
                .Select(g => new { Date = g.Key, Count = g.Count() })
                .ToListAsync();

            var labels = new List<string>();
            var downloadCounts = new List<int>();

            for (int i = 0; i <= 6; i++)
            {
                var date = startDate.AddDays(i);
                labels.Add(date.ToString("dd/MM"));
                downloadCounts.Add(downloads.FirstOrDefault(d => d.Date == date)?.Count ?? 0);
            }

            ChartLabelsJson = JsonSerializer.Serialize(labels);
            DownloadDataJson = JsonSerializer.Serialize(downloadCounts);

            // 5 log gần nhất
            var rawLogs = await _context.DownloadLogs
                .OrderByDescending(d => d.DownloadedAt)
                .Take(5)
                .ToListAsync();

            var resultLogs = new List<LogItem>();
            foreach (var d in rawLogs)
            {
                var ip = d.IPAddress ?? "Unknown";
                var maskedIp = MaskIp(ip);
                var location = await GetGeoLocationAsync(ip);

                resultLogs.Add(new LogItem
                {
                    Action = "Download CV",
                    IPAddress = ip,
                    DisplayIP = maskedIp,
                    Location = location,
                    Time = d.DownloadedAt
                });
            }

            RecentLogs = resultLogs;
        }

        public static string MaskIp(string? ip)
        {
            if (string.IsNullOrWhiteSpace(ip) || ip == "Unknown") return "Unknown";
            if (ip == "::1" || ip == "127.0.0.1") return "Localhost";
            var lastDot = ip.LastIndexOf('.');
            if (lastDot > 0)
            {
                return ip.Substring(0, lastDot) + ".***";
            }
            var lastColon = ip.LastIndexOf(':');
            if (lastColon > 0)
            {
                return ip.Substring(0, lastColon) + ":****";
            }
            return ip;
        }

        private async Task<string> GetGeoLocationAsync(string ip)
        {
            if (string.IsNullOrWhiteSpace(ip) || ip == "Unknown" || ip == "::1" || ip == "127.0.0.1" || ip.StartsWith("192.168.") || ip.StartsWith("10."))
            {
                return "Mạng nội bộ / Localhost";
            }

            var cacheKey = $"geo_ip_{ip.Replace(":", "_")}";
            var cachedLocation = await _cache.SafeGetStringAsync(cacheKey, _logger);
            if (!string.IsNullOrEmpty(cachedLocation))
            {
                return cachedLocation;
            }

            if (_httpClientFactory == null)
            {
                return "Không xác định";
            }

            try
            {
                using var client = _httpClientFactory.CreateClient();
                client.Timeout = TimeSpan.FromSeconds(3);
                var response = await client.GetAsync($"https://ipwho.is/{ip}");
                if (response.IsSuccessStatusCode)
                {
                    using var stream = await response.Content.ReadAsStreamAsync();
                    using var doc = await JsonDocument.ParseAsync(stream);
                    var root = doc.RootElement;
                    if (root.TryGetProperty("success", out var successProp) && successProp.GetBoolean())
                    {
                        var city = root.TryGetProperty("city", out var cityProp) ? cityProp.GetString() : "";
                        var country = root.TryGetProperty("country_code", out var ccProp) ? ccProp.GetString() : "";
                        var isp = root.TryGetProperty("connection", out var connProp) && connProp.TryGetProperty("isp", out var ispProp) ? ispProp.GetString() : "";

                        var locationText = $"{city}, {country}".Trim(',', ' ');
                        if (!string.IsNullOrEmpty(isp)) locationText += $" — {isp}";
                        if (string.IsNullOrEmpty(locationText)) locationText = "Không xác định";

                        await _cache.SafeSetStringAsync(cacheKey, locationText, new DistributedCacheEntryOptions
                        {
                            AbsoluteExpirationRelativeToNow = TimeSpan.FromHours(24)
                        }, _logger);

                        return locationText;
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning("Không thể tra cứu GeoIP cho {IP}: {Msg}", ip, ex.Message);
            }

            return "Không xác định";
        }

        // Helper: gán stats từ cache object sang properties
        private void ApplyStats(DashboardStats stats)
        {
            SongTitles = stats.Titles;
            PlayCounts = stats.Counts;
            TotalSongs = stats.TotalSongs;
            TotalPlays = stats.TotalPlays;
        }

        // =====================================================
        // CACHE SCHEMA — bump CACHE_KEY khi thay đổi
        // =====================================================
        public class DashboardStats
        {
            public string[] Titles { get; init; } = Array.Empty<string>();
            public int[] Counts { get; init; } = Array.Empty<int>();
            public int TotalSongs { get; init; }
            public int TotalPlays { get; init; }
        }
    }
}