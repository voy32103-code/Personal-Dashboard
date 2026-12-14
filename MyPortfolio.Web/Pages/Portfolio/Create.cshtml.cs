using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MyPortfolio.Core.Entities;
using MyPortfolio.Infrastructure.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;
using MyPortfolio.Web.Infrastructure;

namespace MyPortfolio.Web.Pages.Portfolio
{
    [RequestSizeLimit(AudioFiles.RequestBytes)]
    [Authorize(Policy = "OwnerOnly")]
    public class CreateModel : PageModel
    {
        private readonly ApplicationDbContext _context;
        private readonly IDistributedCache _cache;
        private readonly ILogger<CreateModel> _logger;
        private readonly IFileUploadService _fileUploadService; // H-3: DI thay vì duplicate logic

        public CreateModel(
            ApplicationDbContext context,
            IDistributedCache cache,
            ILogger<CreateModel> logger,
            IFileUploadService fileUploadService)
        {
            _context = context;
            _cache = cache;
            _logger = logger;
            _fileUploadService = fileUploadService;
        }

        [BindProperty]
        public PortfolioItem PortfolioItem { get; set; } = new PortfolioItem(); // Tránh null 

        [BindProperty]
        public IFormFile? ImageUpload { get; set; }

        [BindProperty]
        public IFormFile? AudioUpload { get; set; }

        public IActionResult OnGet()
        {
            return Page();
        }

        public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
        {
            // Các giá trị này được bổ sung sau bước kiểm tra biểu mẫu.
            if (string.IsNullOrWhiteSpace(PortfolioItem.ProjectUrl))
            {
                PortfolioItem.ProjectUrl = string.Empty;
                ModelState.Remove("PortfolioItem.ProjectUrl");
            }
            ModelState.Remove("PortfolioItem.ImageUrl");
            if (PortfolioItem.Album?.Length > 300)
                ModelState.AddModelError("PortfolioItem.Album", "Tên album tối đa 300 ký tự.");
            if (!ModelState.IsValid) return Page();

            PortfolioItem.AudioSha256 = null;
            if (AudioUpload != null)
            {
                var check = await AudioFiles.InspectAsync(AudioUpload, _context, null, cancellationToken);
                if (check.Error != null)
                {
                    ModelState.AddModelError("AudioUpload", check.Error);
                    return Page();
                }
                PortfolioItem.AudioSha256 = check.Digest;
            }

            // Danh sách file đã upload để dọn dẹp (Rollback) nếu DB lưu thất bại
            var uploadedPaths = new List<string>();

            try
            {
                // --- H-3: Dùng IFileUploadService thay vì logic được copy-paste ---
                if (ImageUpload != null)
                {
                    var (success, path, error) = await _fileUploadService.SaveImageAsync(ImageUpload, cancellationToken);
                    if (!success)
                    {
                        ModelState.AddModelError("ImageUpload", error!);
                        return Page();
                    }
                    PortfolioItem.ImageUrl = path!;
                    uploadedPaths.Add(path!);
                }
                else
                {
                    PortfolioItem.ImageUrl = "/night-radio/cover.svg";
                }

                if (AudioUpload != null)
                {
                    var (success, path, error) = await _fileUploadService.SaveAudioAsync(AudioUpload, cancellationToken);
                    if (!success)
                    {
                        ModelState.AddModelError("AudioUpload", error!);
                        _fileUploadService.RollbackFiles(uploadedPaths);
                        return Page();
                    }
                    PortfolioItem.AudioUrl = path!;
                    uploadedPaths.Add(path!);
                }
                else
                {
                    PortfolioItem.AudioUrl = string.Empty;
                }

                PortfolioItem.CreatedDate = DateTime.SpecifyKind(DateTime.UtcNow, DateTimeKind.Utc);
                _context.PortfolioItems.Add(PortfolioItem);
                await _context.SaveChangesAsync(cancellationToken);

                // H-1: Dùng CacheKeys constants
                await InvalidateRelevantCachesAsync();
                return RedirectToPage("/Index");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to save portfolio item. Rolling back uploaded files.");
                _fileUploadService.RollbackFiles(uploadedPaths);
                ModelState.AddModelError("", AudioFiles.IsDuplicate(ex) ? AudioFiles.DuplicateMessage
                    : "Đã xảy ra lỗi hệ thống khi lưu dữ liệu. Vui lòng thử lại.");
                return Page();
            }
        }


        // Tăng version key: ngay lập tức vô hiệu hóa mọi biến thể cache (normal, library, mọi từ khóa search)
        private async Task InvalidateRelevantCachesAsync()
        {
            await _cache.IncrementHomeProjectsVersionAsync(_logger);
            await _cache.SafeRemoveAsync(CacheKeys.DashboardStats, _logger);
        }
    }
}