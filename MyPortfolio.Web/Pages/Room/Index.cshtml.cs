using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using MyPortfolio.Infrastructure.Data;

namespace MyPortfolio.Web.Pages.Room;

public class IndexModel(ApplicationDbContext db) : PageModel
{
    public record Item(int Id, string Title, string? Artist, string? AudioUrl, string? VideoUrl,
        string? ImageUrl, string? ProjectUrl, string? Description, bool IsFavorite);

    public List<Item> Items { get; private set; } = [];
    public string Scope { get; private set; } = "guest";

    public async Task<IActionResult> OnGetAsync(string? panel, string? roomId, CancellationToken cancellationToken)
    {
        panel = panel?.ToLowerInvariant() switch
        {
            "city" => "map",
            "projects" => "computer",
            var value => value
        };
        if (roomId != null)
        {
            if (panel != "listen" || !Guid.TryParseExact(roomId, "N", out _)) return NotFound();
            return LocalRedirect("/Room/map?id=" + roomId);
        }
        if (panel is not (null or "decor" or "mochi" or "computer" or "focus" or "map" or "listen"))
            return NotFound();

        if (panel != null && Request.Path.Value?.TrimEnd('/') != "/Room/" + panel)
            return LocalRedirect("/Room/" + panel + (Request.Query["id"].FirstOrDefault() is string idQuery ? QueryString.Create("id", idQuery).Value : ""));

        if (User.FindFirstValue(ClaimTypes.NameIdentifier) is string id)
            Scope = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(id)));

        Items = await db.PortfolioItems.AsNoTracking().OrderByDescending(x => x.CreatedDate)
            .ThenByDescending(x => x.Id)
            .Select(x => new Item(x.Id, x.Title, x.Artist, x.AudioUrl, x.VideoUrl, x.ImageUrl,
                x.ProjectUrl, x.Description, x.IsFavorite)).ToListAsync(cancellationToken);
        return Page();
    }

    public static bool IsExternal(string? link) =>
        Uri.TryCreate(link, UriKind.Absolute, out var uri) &&
        uri.Scheme is "https" or "http" && !string.IsNullOrEmpty(uri.Host) && uri.UserInfo.Length == 0;
}
