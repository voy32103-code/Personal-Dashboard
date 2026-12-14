using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using MyPortfolio.Core.Entities;
using MyPortfolio.Infrastructure.Data;
using Microsoft.Extensions.Caching.Distributed;
using System.Text.Json;
using MyPortfolio.Web.Infrastructure;

namespace MyPortfolio.Web.Pages
{
    public class SkillItem
    {
        public string Name { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string Icon { get; set; } = string.Empty;
        public string Color { get; set; } = string.Empty;
        public string Badge { get; set; } = string.Empty;
        public string BadgeColor { get; set; } = string.Empty;
        public int Progress { get; set; }
    }

    public class ProfileModel : PageModel
    {
        private readonly ApplicationDbContext _context;
        private readonly IDistributedCache _cache;
        private readonly ILogger<ProfileModel> _logger;

        private readonly IWebHostEnvironment? _environment;

        public ProfileModel(ApplicationDbContext context, IDistributedCache cache, ILogger<ProfileModel> logger,
            IWebHostEnvironment? environment = null)
        {
            _context = context;
            _cache = cache;
            _logger = logger;
            _environment = environment;
        }

        public User ProfileUser { get; set; } = default!;
        public bool HasIntro => _environment?.WebRootFileProvider.GetFileInfo("audio/intro.mp3").Exists == true;
        public List<SkillItem> Skills { get; set; } = new();

        public string FullName => ProfileUser?.Name ?? "VÕ HƯNG YÊN";
        public string Title => ProfileUser?.Summary ?? "SE Student @ HUFLIT • .NET Full-Stack Developer";
        public int UserId => ProfileUser?.Id ?? 1;

        // ================================================================
        // 1. LOAD TRANG PROFILE
        // ================================================================
        // C-4: Không hardcode id != 1 — lấy user đầu tiên trong DB (sau khi seed)
        public async Task<IActionResult> OnGetAsync()
        {
            User? user = null;

            // 1. Đọc User từ Distributed Cache
            var cachedUserJson = await _cache.SafeGetStringAsync(CacheKeys.ProfileUser, _logger);
            if (!string.IsNullOrEmpty(cachedUserJson))
            {
                try
                {
                    user = JsonSerializer.Deserialize<User>(cachedUserJson);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Failed to deserialize cached user for key {Key}, removing stale cache.", CacheKeys.ProfileUser);
                    await _cache.SafeRemoveAsync(CacheKeys.ProfileUser, _logger);
                }
            }

            // 2. Cache miss -> Query DB và ghi vào cache
            if (user == null)
            {
                user = await _context.Users
                    .AsNoTracking()
                    .OrderBy(u => u.Id)
                    .FirstOrDefaultAsync();

                if (user != null)
                {
                    var userCacheOptions = new DistributedCacheEntryOptions
                    {
                        AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(10)
                    };
                    await _cache.SafeSetStringAsync(CacheKeys.ProfileUser, JsonSerializer.Serialize(user), userCacheOptions, _logger);
                }
            }

            // Skills từ cache (an toàn qua SafeCacheExtensions)
            var cachedSkills = await _cache.SafeGetStringAsync(CacheKeys.ProfileSkills, _logger);
            if (cachedSkills != null)
            {
                Skills = JsonSerializer.Deserialize<List<SkillItem>>(cachedSkills) ?? BuildDefaultSkills();
            }
            else
            {
                Skills = BuildDefaultSkills();
                var cacheOptions = new DistributedCacheEntryOptions
                {
                    AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(10)
                };
                await _cache.SafeSetStringAsync(CacheKeys.ProfileSkills, JsonSerializer.Serialize(Skills), cacheOptions, _logger);
            }

            // Nếu không tìm thấy user (seed chưa chạy), dùng fallback tạm
            if (user == null)
            {
                user = new User
                {
                    Name = "VÕ HƯNG YÊN",
                    Summary = "SE Student @ HUFLIT • .NET Full-Stack Developer",
                    AvatarPath = "/images/no-image.png",
                };
            }

            ProfileUser = user;
            return Page();
        }

        private static List<SkillItem> BuildDefaultSkills() => new()
        {
            new SkillItem { Name = ".NET 9 & System Architecture", Description = "Razor Pages, SignalR", Icon = "fab fa-microsoft", Color = "text-primary", Badge = "Core", BadgeColor = "bg-primary", Progress = 95 },
            new SkillItem { Name = "Database & EF Core", Description = "Neon PostgreSQL & LINQ", Icon = "fas fa-database", Color = "text-info", Badge = "Data", BadgeColor = "bg-info", Progress = 90 },
            new SkillItem { Name = "Redis Distributed Caching", Description = "Cache-Aside, Performance", Icon = "fas fa-bolt", Color = "text-warning", Badge = "Speed", BadgeColor = "bg-warning text-dark", Progress = 85 },
            new SkillItem { Name = "Security & OAuth 2.0", Description = "Google Auth, Anti-Traversal", Icon = "fas fa-shield-alt", Color = "text-danger", Badge = "Sec", BadgeColor = "bg-danger", Progress = 88 }
        };

        // ================================================================
        // 2. DOWNLOAD CV TĨNH 
        // ================================================================
        public async Task<IActionResult> OnPostDownloadCvAsync()
        {
            var webRoot = _environment?.WebRootPath ?? Path.Combine(AppContext.BaseDirectory, "wwwroot");
            var path = Path.Combine(webRoot, "uploads", "HungYen_CV.pdf");
            byte[] pdf;
            try
            {
                pdf = await System.IO.File.ReadAllBytesAsync(path);
            }
            catch (IOException ex)
            {
                _logger.LogWarning(ex, "Không thể đọc CV.");
                return NotFound("Không thể đọc file CV.");
            }
            if (pdf.Length == 0) return NotFound("File CV trống.");

            var user = await _context.Users.OrderBy(u => u.Id).FirstOrDefaultAsync();
            if (user == null) return NotFound();

            await using var transaction = _context.Database.IsRelational()
                ? await _context.Database.BeginTransactionAsync() : null;
            _context.DownloadLogs.Add(new DownloadLog
            {
                UserId = user.Id,
                DownloadedAt = DateTime.UtcNow,
                IPAddress = HttpContext?.Connection.RemoteIpAddress?.ToString() ?? "Unknown",
                UserAgent = Request?.Headers.UserAgent.ToString() ?? "Unknown"
            });
            if (transaction == null)
                user.CvDownloadCount++;
            else
                await _context.Users.Where(u => u.Id == user.Id)
                    .ExecuteUpdateAsync(s => s.SetProperty(u => u.CvDownloadCount, u => u.CvDownloadCount + 1));

            await _context.SaveChangesAsync();
            if (transaction != null) await transaction.CommitAsync();
            await _cache.SafeRemoveAsync(CacheKeys.ProfileUser, _logger);
            await _cache.SafeRemoveAsync(CacheKeys.DashboardAnalytics, _logger);
            return File(pdf, "application/pdf", "CV_FULLSTACKDEVELOPER_VOHUNGYEN.pdf");
        }
    }
}