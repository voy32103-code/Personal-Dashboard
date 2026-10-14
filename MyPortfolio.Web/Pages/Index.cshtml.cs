using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using MyPortfolio.Core.Entities;
using MyPortfolio.Core.DTOs;
using MyPortfolio.Infrastructure.Data;
using Microsoft.Extensions.Caching.Distributed;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using MyPortfolio.Web.Infrastructure;

namespace MyPortfolio.Web.Pages
{
    [ValidateAntiForgeryToken]
    public class IndexModel : PageModel
    {
        private readonly ApplicationDbContext _context;
        private readonly IDistributedCache _cache;
        private readonly ILogger<IndexModel> _logger;
        private readonly IAuthorizationService? _authorizationService;

        public IndexModel(
            ApplicationDbContext context,
            IDistributedCache cache,
            ILogger<IndexModel> logger,
            IAuthorizationService? authorizationService = null)
        {
            _context = context;
            _cache = cache;
            _logger = logger;
            _authorizationService = authorizationService;
        }

        public IList<PortfolioItemDto> Projects { get; set; } = new List<PortfolioItemDto>();

        [BindProperty(SupportsGet = true)]
        public string? SearchString { get; set; }

        [BindProperty(SupportsGet = true)]
        public string? Mode { get; set; }

        public async Task<IActionResult> OnGetAsync()
        {
            string modeKey = string.IsNullOrEmpty(Mode) ? "normal" : Mode.ToLower();
            string searchKey = string.IsNullOrEmpty(SearchString) ? "none" : SearchString.ToLower().Trim();
            // Lấy version hiện tại để nhúng vào cache key — bảo đảm invalidation toàn diện cho mọi search/mode
            var version = await _cache.GetHomeProjectsVersionAsync(_logger);
            string cacheKey = CacheKeys.HomeProjects(modeKey, searchKey, version);

            ViewData["Title"] = (modeKey == "library") ? "Thư Viện Của Tôi" : "Trang Chủ";

            // --- 1. THỬ LẤY TỪ CACHE (An toàn với SafeGetStringAsync) ---
            var cachedData = await _cache.SafeGetStringAsync(cacheKey, _logger);

            if (!string.IsNullOrEmpty(cachedData))
            {
                try
                {
                    var cached = JsonSerializer.Deserialize<List<PortfolioItemDto>>(cachedData);
                    if (cached == null) throw new InvalidOperationException("Deserialization trả về null.");

                    Projects = cached;
                    _logger.LogInformation("Cache HIT: {CacheKey}", cacheKey);
                    return Page();
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Cache read failed for key: {CacheKey}. Removing stale cache.", cacheKey);
                    await _cache.SafeRemoveAsync(cacheKey, _logger);
                }
            }

            // --- 2. GỌI DATABASE ---
            _logger.LogInformation("Cache MISS, querying DB: {CacheKey}", cacheKey);

            try
            {
                var query = _context.PortfolioItems.AsNoTracking();

                if (!string.IsNullOrEmpty(SearchString))
                {
                    var keyword = SearchString.ToLower();
                    query = query.Where(s =>
                        s.Title.ToLower().Contains(keyword) ||
                        (s.Artist != null && s.Artist.ToLower().Contains(keyword)) ||
                        s.Description.ToLower().Contains(keyword));
                }

                if (modeKey == "library")
                    query = query.Where(s => s.IsFavorite == true);

                Projects = await query
                    .OrderByDescending(s => s.CreatedDate)
                    .Select(s => new PortfolioItemDto
                    {
                        Id = s.Id,
                        Title = s.Title,
                        Description = s.Description,
                        ImageUrl = s.ImageUrl,
                        ProjectUrl = s.ProjectUrl,
                        CreatedDate = s.CreatedDate,
                        AudioUrl = s.AudioUrl,
                        VideoUrl = s.VideoUrl,
                        Artist = s.Artist,
                        IsFavorite = s.IsFavorite,
                        PlayCount = s.PlayCount
                    })
                    .ToListAsync();

                // Chỉ cache khi có dữ liệu (Cache DTO nhỏ gọn, không chứa Lyrics)
                if (Projects.Any())
                {
                    var options = new DistributedCacheEntryOptions()
                        .SetAbsoluteExpiration(TimeSpan.FromMinutes(10));

                    await _cache.SafeSetStringAsync(cacheKey, JsonSerializer.Serialize(Projects), options, _logger);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "DB query failed for key: {CacheKey}", cacheKey);
                Projects = new List<PortfolioItemDto>();
                TempData["ErrorMessage"] = "Không thể tải dữ liệu. Vui lòng thử lại sau.";
            }

            return Page();
        }

        // Tăng version key: ngay lập tức vô hiệu hóa mọi biến thể cache (normal, library, mọi từ khóa search)
        private async Task InvalidateProjectsCache()
        {
            await _cache.IncrementHomeProjectsVersionAsync(_logger);
            await _cache.SafeRemoveAsync(CacheKeys.DashboardStats, _logger);
        }

        // --- 4. TOGGLE TIM (POST) ---
        public async Task<IActionResult> OnPostToggleHeartAsync(int id)
        {
            if (User.Identity?.IsAuthenticated != true)
            {
                if (Request.Headers["X-Requested-With"] == "XMLHttpRequest")
                    return new JsonResult(new { success = false, message = "Bạn cần đăng nhập để thực hiện chức năng này.", error = "Bạn cần đăng nhập để thực hiện chức năng này." }) { StatusCode = StatusCodes.Status401Unauthorized };

                return Challenge();
            }

            if (_authorizationService != null)
            {
                var authResult = await _authorizationService.AuthorizeAsync(User, null, "OwnerOnly");
                if (!authResult.Succeeded)
                {
                    if (Request.Headers["X-Requested-With"] == "XMLHttpRequest")
                        return new JsonResult(new { success = false, message = "Chỉ chủ sở hữu (Owner) mới có quyền chỉnh sửa danh sách yêu thích.", error = "Chỉ chủ sở hữu (Owner) mới có quyền chỉnh sửa danh sách yêu thích." }) { StatusCode = StatusCodes.Status403Forbidden };

                    return Forbid();
                }
            }

            var item = await _context.PortfolioItems.FindAsync(id);

            if (item == null)
                return new JsonResult(new { success = false, message = "Không tìm thấy item." });

            item.IsFavorite = !item.IsFavorite;
            await _context.SaveChangesAsync();
            await InvalidateProjectsCache();

            return new JsonResult(new { success = true, isFavorite = item.IsFavorite });
        }

        // --- 5. ĐẾM LƯỢT NGHE (POST) ---
        public async Task<IActionResult> OnPostCountPlayAsync(int id)
        {
            var affectedRows = await _context.PortfolioItems
                .Where(p => p.Id == id)
                .ExecuteUpdateAsync(s => s.SetProperty(p => p.PlayCount, p => p.PlayCount + 1));

            if (affectedRows == 0)
                return new JsonResult(new { success = false, message = "Không tìm thấy bài hát." });

            var newCount = await _context.PortfolioItems
                .Where(p => p.Id == id)
                .Select(p => p.PlayCount)
                .FirstOrDefaultAsync();

            return new JsonResult(new { success = true, newCount = newCount });
        }
    }
}