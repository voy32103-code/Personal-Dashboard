using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using System.Diagnostics;
using Microsoft.AspNetCore.RateLimiting;
using MyPortfolio.Core.Entities;
using MyPortfolio.Infrastructure.Data;
using MyPortfolio.Web.Infrastructure;

namespace MyPortfolio.Web.Controllers.Api;

[ApiController]
[Route("api/[controller]")]
[Authorize] // H-5: Chỉ admin/authed user mới được xem system info — tránh rò rỉ thông tin server
public class SystemMetricsController : ControllerBase
{
    // API endpoint mẫu: /api/systemmetrics
    [HttpGet]
    public IActionResult GetSystemInfo()
    {
        var process = Process.GetCurrentProcess();
        
        return Ok(new
        {
            Status = "Healthy",
            Uptime = DateTime.UtcNow - process.StartTime.ToUniversalTime(),
            MemoryUsageMB = process.WorkingSet64 / (1024 * 1024),
            ThreadCount = process.Threads.Count,
            Timestamp = DateTime.UtcNow
        });
    }

    [HttpPost("contact")]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting("contact")]
    public async Task<IActionResult> SubmitContact(
        [FromBody] DTOs.ContactFormDto contactForm,
        [FromServices] ApplicationDbContext db,
        [FromServices] IContactNotifier notifier,
        [FromServices] ILogger<SystemMetricsController> logger,
        CancellationToken cancellationToken)
    {
        var message = new ContactMessage
        {
            Name = contactForm.Name.Trim(),
            Email = contactForm.Email.Trim(),
            Message = contactForm.Message.Trim()
        };
        db.ContactMessages.Add(message);
        await db.SaveChangesAsync(cancellationToken);

        try
        {
            await notifier.NotifyAsync(message);
        }
        catch (Exception ex)
        {
            // Không yêu cầu khách gửi lại khi lời nhắn đã được lưu.
            logger.LogWarning("Không gửi được thông báo cho lời nhắn {Id} ({ErrorType}).",
                message.Id, ex.GetType().Name);
        }
        return Ok(new { message = "Đã nhận lời nhắn của bạn. Cảm ơn bạn đã liên hệ!" });
    }
}
