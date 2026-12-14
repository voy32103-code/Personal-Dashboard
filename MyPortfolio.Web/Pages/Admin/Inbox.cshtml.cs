using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using MyPortfolio.Core.Entities;
using MyPortfolio.Infrastructure.Data;

namespace MyPortfolio.Web.Pages.Admin;

[Authorize(Policy = "OwnerOnly")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class InboxModel(ApplicationDbContext context) : PageModel
{
    private const int PageSize = 20;
    public List<ContactMessage> Messages { get; private set; } = [];
    public int? OlderThan { get; private set; }

    public async Task OnGetAsync(int? before, CancellationToken cancellationToken)
    {
        var query = context.ContactMessages.AsNoTracking();
        if (before.HasValue) query = query.Where(m => m.Id < before.Value);
        Messages = await query.OrderByDescending(m => m.Id).Take(PageSize + 1).ToListAsync(cancellationToken);
        if (Messages.Count > PageSize)
        {
            Messages.RemoveAt(PageSize);
            OlderThan = Messages[^1].Id;
        }
    }
}
