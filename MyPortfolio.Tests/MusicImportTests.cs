using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using MyPortfolio.Infrastructure.Data;
using MyPortfolio.Web.Infrastructure;
using MyPortfolio.Web.Pages.Portfolio;

namespace MyPortfolio.Tests;

public class MusicImportTests : IDisposable
{
    readonly ApplicationDbContext db = new(new DbContextOptionsBuilder<ApplicationDbContext>()
        .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
    readonly Mock<IFileUploadService> files = new();
    readonly Mock<IDistributedCache> cache = new();
    ImportModel Page => new(db, files.Object, cache.Object, NullLogger<ImportModel>.Instance);

    static FormFile File(string name, string content = "fLaC1234567890")
    {
        var stream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(content));
        return new FormFile(stream, 0, stream.Length, "audio", name);
    }

    [Fact]
    public void OwnerOnly()
    {
        var policy = Assert.Single(typeof(ImportModel).GetCustomAttributes(typeof(AuthorizeAttribute), false));
        Assert.Equal("OwnerOnly", ((AuthorizeAttribute)policy).Policy);
    }

    [Theory]
    [InlineData("empty.flac", "")]
    [InlineData("bad.flac", "this is not flac")]
    [InlineData("unknown.txt", "fLaC1234567890")]
    [InlineData("wrong.wav", "OggS1234567890")]
    public async Task InvalidInputNeverReachesStorage(string name, string content)
    {
        var result = await Page.OnPostAsync(File(name, content), null, "Song", null, null, default);
        Assert.IsType<BadRequestObjectResult>(result);
        Assert.Empty(files.Invocations);
        Assert.Empty(db.PortfolioItems);
    }

    [Fact]
    public async Task RepeatedUploadWithDifferentNameIsIdempotent()
    {
        files.Setup(f => f.SaveAudioAsync(It.IsAny<IFormFile>(), default))
            .ReturnsAsync((true, "/track.mp3", null));
        var first = await Page.OnPostAsync(File("A.FLAC"), null, "Song", "Singer", "Album", default);
        Assert.IsType<JsonResult>(first);
        var second = await Page.OnPostAsync(File("renamed.flac"), null, "Other", "B", null, default);
        Assert.Equal(409, Assert.IsType<JsonResult>(second).StatusCode);
        Assert.Single(files.Invocations);
        var row = Assert.Single(db.PortfolioItems);
        Assert.Equal("Album", row.Album);
        Assert.Equal("Singer", row.Artist);
        Assert.Equal(64, row.AudioSha256?.Length);
        Assert.Null((await AudioFiles.InspectAsync(File("song.flac"), db, row.Id, default)).Error);
        Assert.NotEmpty(cache.Invocations);
    }

    [Fact]
    public async Task StorageErrorRollsBackOnlyTheNewCover()
    {
        var cover = File("cover.jpg");
        var audio = File("song.flac");
        files.Setup(f => f.SaveImageAsync(cover, default)).ReturnsAsync((true, "/picture.jpg", null));
        files.Setup(f => f.SaveAudioAsync(audio, default)).ReturnsAsync((false, null, "Failed"));
        var result = await Page.OnPostAsync(audio, cover, "Song", null, null, default);
        Assert.IsType<BadRequestObjectResult>(result);
        files.Verify(f => f.RollbackFiles(It.Is<IEnumerable<string>>(x => x.Single() == "/picture.jpg")));
        Assert.Empty(db.PortfolioItems);
    }

    public void Dispose() => db.Dispose();
}
