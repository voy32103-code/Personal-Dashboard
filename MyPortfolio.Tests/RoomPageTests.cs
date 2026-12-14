using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using MyPortfolio.Core.Entities;
using MyPortfolio.Infrastructure.Data;
using MyPortfolio.Web.Pages.Room;

namespace MyPortfolio.Tests;

public class RoomPageTests
{
    [Fact]
    public async Task EmptyLibraryAndMixedItemAreReadWithoutSeeding()
    {
        await using var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        var page = new IndexModel(db) { PageContext = new PageContext { HttpContext = new DefaultHttpContext() } };
        page.Request.Path = "/Room/computer";
        Assert.IsType<PageResult>(await page.OnGetAsync("computer", null, default));
        Assert.Empty(page.Items);
        Assert.Equal("guest", page.Scope);
        db.PortfolioItems.Add(new PortfolioItem
        {
            Title = new string('x', 150), AudioUrl = "/song.mp3", ProjectUrl = "https://example.org"
        });
        await db.SaveChangesAsync();
        await page.OnGetAsync("computer", null, default);
        var item = Assert.Single(page.Items);
        Assert.True(IndexModel.IsExternal(item.ProjectUrl));
        Assert.Equal("/song.mp3", item.AudioUrl);
        Assert.Empty(item.ImageUrl!);
    }

    [Theory]
    [InlineData("javascript:void(0)")]
    [InlineData("https://user@example.org")]
    [InlineData("//example.org")]
    [InlineData("/relative")]
    [InlineData(null)]
    public void LinksMustBeExternalHttpUrls(string? value) => Assert.False(IndexModel.IsExternal(value));
}
