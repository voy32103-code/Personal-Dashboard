using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using MyPortfolio.Infrastructure.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;
using System.Text.Json;
using System.Net;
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
            // Gom Count + Sum thành 1 truy vấn duy nhất — không dùng Task.WhenAll trên cùng DbContext
            // Top Trending = tổng lượt nghe (PlayCount) mỗi project
            // =====================================================
            _logger.LogInformation("🔴 Dashboard: gọi DB [{Key}]", CACHE_KEY);

            var aggregate = await _context.PortfolioItems
                .AsNoTracking()
                .GroupBy(_ => 1)
                .Select(g => new
                {
                    TotalSongs = g.Count(),
                    TotalPlays = g.Sum(p => p.PlayCount)
                })
                .FirstOrDefaultAsync();

            TotalSongs = aggregate?.TotalSongs ?? 0;
            TotalPlays = aggregate?.TotalPlays ?? 0;

            if (TotalSongs > 0)
            {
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

            await LoadAnalyticsAsync();
        }

        // =====================================================
        // LOAD ANALYTICS: CV Downloads, QR Scans, Chart, Logs
        // Cache analytics 2 phút qua SafeCache (Item 9)
        // Lưu ý: DbContext không thread-safe nên các query DB chạy tuần tự;
        // Task.WhenAll chỉ dùng cho HTTP external geo lookup.
        // =====================================================
        private async Task LoadAnalyticsAsync()
        {
            // 1. Thử lấy Analytics từ cache (TTL 2 phút)
            var cachedAnalyticsJson = await _cache.SafeGetStringAsync(CacheKeys.DashboardAnalytics, _logger);
            if (!string.IsNullOrEmpty(cachedAnalyticsJson))
            {
                try
                {
                    var analytics = JsonSerializer.Deserialize<DashboardAnalytics>(cachedAnalyticsJson);
                    if (analytics != null)
                    {
                        TotalDownloads = analytics.TotalDownloads;
                        ChartLabelsJson = analytics.ChartLabelsJson;
                        DownloadDataJson = analytics.DownloadDataJson;
                        RecentLogs = analytics.RecentLogs;
                        _logger.LogInformation("🟢 Dashboard: lấy Analytics từ Redis [{Key}]", CacheKeys.DashboardAnalytics);
                        return;
                    }
                }
                catch (JsonException ex)
                {
                    _logger.LogWarning("❌ Cache Analytics lỗi: {Msg}. Đang xóa...", ex.Message);
                    await _cache.SafeRemoveAsync(CacheKeys.DashboardAnalytics, _logger);
                }
            }

            _logger.LogInformation("🔴 Dashboard: tính toán Analytics từ DB [{Key}]", CacheKeys.DashboardAnalytics);

            // 2. Cache miss -> Thực hiện query DB tuần tự trên cùng DbContext
            TotalDownloads = await _context.DownloadLogs.AsNoTracking().CountAsync();

            // Biểu đồ 7 ngày qua
            var startDate = DateTime.UtcNow.AddDays(-6).Date;

            var downloads = await _context.DownloadLogs
                .AsNoTracking()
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

            const int maxGeoLookups = 5;
            // 5 log gần nhất (giới hạn tối đa N IP)
            var rawLogs = await _context.DownloadLogs
                .AsNoTracking()
                .OrderByDescending(d => d.DownloadedAt)
                .Take(maxGeoLookups)
                .ToListAsync();

            // Timeout tổng 4s cho toàn bộ lookup song song
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(4));
            var cancellationToken = cts.Token;

            // Chạy lookup song song với Task.WhenAll (chỉ gọi HTTP ngoài, KHÔNG dùng DbContext)
            var lookupTasks = rawLogs.Select(async d =>
            {
                var ip = d.IPAddress ?? "Unknown";
                var maskedIp = MaskIp(ip);
                var location = await GetGeoLocationAsync(ip, cancellationToken);

                return new LogItem
                {
                    Action = "Download CV",
                    IPAddress = ip,
                    DisplayIP = maskedIp,
                    Location = location,
                    Time = d.DownloadedAt
                };
            }).ToList();

            var resultLogs = await Task.WhenAll(lookupTasks);
            RecentLogs = resultLogs.ToList();

            // 3. Cache analytics 2 phút qua SafeCache
            var analyticsToCache = new DashboardAnalytics
            {
                TotalDownloads = TotalDownloads,
                ChartLabelsJson = ChartLabelsJson,
                DownloadDataJson = DownloadDataJson,
                RecentLogs = RecentLogs
            };

            await _cache.SafeSetStringAsync(
                CacheKeys.DashboardAnalytics,
                JsonSerializer.Serialize(analyticsToCache),
                new DistributedCacheEntryOptions()
                    .SetAbsoluteExpiration(TimeSpan.FromMinutes(2)),
                _logger
            );
        }

        public static bool IsInternalOrPrivateIp(string? ip)
        {
            if (string.IsNullOrWhiteSpace(ip) || ip == "Unknown")
                return true;

            if (!IPAddress.TryParse(ip.Trim(), out var address))
                return false;

            if (IPAddress.IsLoopback(address))
                return true;

            if (address.IsIPv4MappedToIPv6)
                address = address.MapToIPv4();

            if (address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)
            {
                var bytes = address.GetAddressBytes();
                // 10.0.0.0/8
                if (bytes[0] == 10) return true;
                // 172.16.0.0/12 (172.16.0.0 đến 172.31.255.255)
                if (bytes[0] == 172 && bytes[1] >= 16 && bytes[1] <= 31) return true;
                // 192.168.0.0/16
                if (bytes[0] == 192 && bytes[1] == 168) return true;
                // 169.254.0.0/16 (IPv4 Link-local)
                if (bytes[0] == 169 && bytes[1] == 254) return true;
                // 127.0.0.0/8 (Loopback)
                if (bytes[0] == 127) return true;

                return false;
            }

            if (address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetworkV6)
            {
                // IPv6 Link-local (fe80::/10) hoặc Site-local
                if (address.IsIPv6LinkLocal || address.IsIPv6SiteLocal) return true;

                var bytes = address.GetAddressBytes();
                // Unique Local Address fc00::/7 (bytes[0] & 0xfe == 0xfc)
                if ((bytes[0] & 0xFE) == 0xFC) return true;

                return false;
            }

            return false;
        }

        public static string MaskIp(string? ip)
        {
            if (string.IsNullOrWhiteSpace(ip) || ip == "Unknown") return "Unknown";
            if (ip == "::1" || ip == "127.0.0.1" || ip.Equals("localhost", StringComparison.OrdinalIgnoreCase)) return "Localhost";
            if (IPAddress.TryParse(ip.Trim(), out var addr) && IPAddress.IsLoopback(addr)) return "Localhost";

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

        public static string GetAnonymizedSubnetIp(string? ip)
        {
            if (string.IsNullOrWhiteSpace(ip) || ip == "Unknown") return "Unknown";
            if (!IPAddress.TryParse(ip.Trim(), out var address)) return ip;

            if (address.IsIPv4MappedToIPv6)
                address = address.MapToIPv4();

            if (address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)
            {
                var bytes = address.GetAddressBytes();
                bytes[3] = 0; // Thay thế octet cuối bằng 0 (/24 subnet)
                return new IPAddress(bytes).ToString();
            }

            if (address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetworkV6)
            {
                var bytes = address.GetAddressBytes();
                // Giữ lại 48-bit prefix, zero các byte còn lại (/48 subnet)
                for (int i = 6; i < 16; i++)
                {
                    bytes[i] = 0;
                }
                return new IPAddress(bytes).ToString();
            }

            return ip;
        }

        private async Task<string> GetGeoLocationAsync(string ip, CancellationToken cancellationToken = default)
        {
            if (IsInternalOrPrivateIp(ip))
            {
                return "Mạng nội bộ / Localhost";
            }

            // Anonymize IP thành subnet /24 (IPv4) hoặc /48 (IPv6) trước khi gửi ra bên ngoài
            var anonymizedIp = GetAnonymizedSubnetIp(ip);
            var cacheKey = $"geo_ip_{anonymizedIp.Replace(":", "_")}";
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
                // Chỉ gửi subnet đã che, bên thứ 3 không bao giờ nhận IP thật của khách
                var response = await client.GetAsync($"https://ipwho.is/{anonymizedIp}", cancellationToken);
                if (response.IsSuccessStatusCode)
                {
                    using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
                    using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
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
            catch (OperationCanceledException)
            {
                _logger.LogWarning("Timeout khi tra cứu GeoIP cho {IP}", ip);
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

        public class DashboardAnalytics
        {
            public int TotalDownloads { get; set; }
            public string ChartLabelsJson { get; set; } = "[]";
            public string DownloadDataJson { get; set; } = "[]";
            public List<LogItem> RecentLogs { get; set; } = new();
        }
    }
}