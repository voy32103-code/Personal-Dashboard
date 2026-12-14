using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using MyPortfolio.Core.Entities;
using MyPortfolio.Infrastructure.Data;
using MyPortfolio.Web.Infrastructure;

namespace MyPortfolio.Web.Pages.Portfolio;

[Authorize(Policy = "OwnerOnly")]
[RequestSizeLimit(AudioFiles.RequestBytes)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ImportModel(ApplicationDbContext db, IFileUploadService files,
    IDistributedCache cache, ILogger<ImportModel> logger) : PageModel
{
    public async Task<JsonResult> OnGetCatalogueAsync(CancellationToken ct)
    {
        var tracks = await db.PortfolioItems.AsNoTracking()
            .Where(t => t.AudioUrl != null && t.AudioUrl != "")
            .Select(t => new { t.Title, t.Artist, hash = t.AudioSha256 })
            .ToListAsync(ct);
        return new JsonResult(tracks);
    }

    private static JsonResult Duplicate() =>
        new(new { error = AudioFiles.DuplicateMessage }) { StatusCode = StatusCodes.Status409Conflict };

    // One item per request. A failed item never rolls back an earlier track.
    public async Task<IActionResult> OnPostAsync(IFormFile? audio, IFormFile? cover,
        string? title, string? artist, string? album, CancellationToken ct)
    {
        if (!ModelState.IsValid || audio == null || string.IsNullOrWhiteSpace(title))
            return BadRequest(new { error = "Hãy chọn tệp âm thanh và nhập tên bài hát." });
        if (title.Length > 200 || artist?.Length > 300 || album?.Length > 300)
            return BadRequest(new { error = "Tên bài tối đa 200 ký tự, nghệ sĩ và album tối đa 300 ký tự." });
        if (cover?.Length > 10 * 1024 * 1024)
            return BadRequest(new { error = "Ảnh bìa vượt quá 10 MB." });

        var uploaded = new List<string>();
        var saved = false;
        var item = new PortfolioItem
        {
            Title = title.Trim(), Artist = artist?.Trim(), Album = album?.Trim(),
            Description = album?.Trim() ?? artist?.Trim() ?? title.Trim(),
            ImageUrl = "/night-radio/cover.svg"
        };
        try
        {
            var check = await AudioFiles.InspectAsync(audio, db, null, ct);
            if (check.Error != null)
            {
                if (check.Digest != null) return Duplicate();
                return BadRequest(new { error = check.Error });
            }
            item.AudioSha256 = check.Digest;
            if (cover != null)
            {
                var image = await files.SaveImageAsync(cover, ct);
                if (!image.Success || image.RelativePath == null)
                    return BadRequest(new { error = image.ErrorMessage ?? "Không lưu được ảnh bìa." });
                item.ImageUrl = image.RelativePath;
                uploaded.Add(item.ImageUrl);
            }
            var track = await files.SaveAudioAsync(audio, ct);
            if (!track.Success || track.RelativePath == null)
                return BadRequest(new { error = track.ErrorMessage ?? "Không lưu được âm thanh." });
            item.AudioUrl = track.RelativePath;
            uploaded.Add(item.AudioUrl);
            db.PortfolioItems.Add(item);
            await db.SaveChangesAsync(ct);
            saved = true;
        }
        catch (Exception ex) when (AudioFiles.IsDuplicate(ex))
        {
            return Duplicate();
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Music import failed");
            return new JsonResult(new { error = "Không lưu được bài hát. Hãy thử lại." }) { StatusCode = 500 };
        }
        finally
        {
            if (!saved && uploaded.Count > 0) files.RollbackFiles(uploaded);
        }

        await cache.IncrementHomeProjectsVersionAsync(logger);
        await cache.SafeRemoveAsync(CacheKeys.DashboardStats, logger);
        return new JsonResult(new { id = item.Id, hash = item.AudioSha256 });
    }
}
