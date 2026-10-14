using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Moq;
using Moq.Protected;
using MyPortfolio.Core.Entities;
using MyPortfolio.Core.Interfaces;
using MyPortfolio.Core.Models;
using MyPortfolio.Infrastructure.Data;
using MyPortfolio.Infrastructure.Services;
using MyPortfolio.Web.Controllers;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;

namespace MyPortfolio.Tests
{
    public class LyricsServiceTests
    {
        [Fact]
        public async Task LrcLibLyricsService_ReturnsSyncedLyrics_WhenApiSucceeds()
        {
            // Arrange
            var responsePayload = new
            {
                id = 123,
                name = "Test Song",
                trackName = "Test Song",
                artistName = "Test Artist",
                syncedLyrics = "[00:10.50]Hello world\n[00:15.00]Second line",
                plainLyrics = "Hello world\nSecond line",
                instrumental = false
            };

            var mockHandler = new Mock<HttpMessageHandler>();
            mockHandler.Protected()
                .Setup<Task<HttpResponseMessage>>(
                    "SendAsync",
                    ItExpr.IsAny<HttpRequestMessage>(),
                    ItExpr.IsAny<CancellationToken>())
                .ReturnsAsync(new HttpResponseMessage
                {
                    StatusCode = HttpStatusCode.OK,
                    Content = new StringContent(JsonSerializer.Serialize(responsePayload))
                });

            var httpClient = new HttpClient(mockHandler.Object)
            {
                BaseAddress = new Uri("https://lrclib.net/api/")
            };

            var loggerMock = new Mock<ILogger<LrcLibLyricsService>>();
            var service = new LrcLibLyricsService(httpClient, loggerMock.Object);

            // Act
            var result = await service.GetLyricsAsync("Test Song", "Test Artist");

            // Assert
            Assert.NotNull(result);
            Assert.Equal("Test Song", result.TrackName);
            Assert.Equal("Test Artist", result.ArtistName);
            Assert.Contains("[00:10.50]Hello world", result.SyncedLyrics);
        }

        [Fact]
        public async Task LyricsController_AutoFill_UpdatesDatabase_WhenLyricsFound()
        {
            // Arrange
            var options = new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
                .Options;

            using var context = new ApplicationDbContext(options);
            var item = new PortfolioItem
            {
                Id = 1,
                Title = "Bài Ca Hy Vọng",
                Artist = "Ca Sĩ A",
                Lyrics = null
            };
            context.PortfolioItems.Add(item);
            await context.SaveChangesAsync();

            var lyricsServiceMock = new Mock<ILyricsService>();
            lyricsServiceMock
                .Setup(s => s.GetLyricsAsync("Bài Ca Hy Vọng", "Ca Sĩ A", It.IsAny<CancellationToken>()))
                .ReturnsAsync(new LyricsResult
                {
                    TrackName = "Bài Ca Hy Vọng",
                    ArtistName = "Ca Sĩ A",
                    SyncedLyrics = "[00:05.00]Từng đàn chim bay"
                });

            var loggerMock = new Mock<ILogger<LyricsController>>();
            var controller = new LyricsController(lyricsServiceMock.Object, context, loggerMock.Object);

            // Act
            var result = await controller.AutoFillLyrics(1, CancellationToken.None);

            // Assert
            var okResult = Assert.IsType<OkObjectResult>(result);
            var updatedItem = await context.PortfolioItems.FindAsync(1);
            Assert.NotNull(updatedItem);
            Assert.Equal("[00:05.00]Từng đàn chim bay", updatedItem.Lyrics);
        }

        [Fact]
        public async Task LrcLibLyricsService_CachesSuccessfulResult_AndServesFromCache()
        {
            var responsePayload = new
            {
                id = 999,
                name = "Cached Song",
                trackName = "Cached Song",
                artistName = "Cached Artist",
                syncedLyrics = "[00:01.00]Line 1",
                plainLyrics = "Line 1"
            };

            var mockHandler = new Mock<HttpMessageHandler>();
            mockHandler.Protected()
                .Setup<Task<HttpResponseMessage>>(
                    "SendAsync",
                    ItExpr.IsAny<HttpRequestMessage>(),
                    ItExpr.IsAny<CancellationToken>())
                .ReturnsAsync(new HttpResponseMessage
                {
                    StatusCode = HttpStatusCode.OK,
                    Content = new StringContent(JsonSerializer.Serialize(responsePayload))
                });

            var httpClient = new HttpClient(mockHandler.Object)
            {
                BaseAddress = new Uri("https://lrclib.net/api/")
            };

            var loggerMock = new Mock<ILogger<LrcLibLyricsService>>();
            var memoryCacheOptions = Microsoft.Extensions.Options.Options.Create(new MemoryDistributedCacheOptions());
            IDistributedCache cache = new MemoryDistributedCache(memoryCacheOptions);

            var service = new LrcLibLyricsService(httpClient, loggerMock.Object, cache);

            // 1st call: Misses cache, calls HTTP handler
            var result1 = await service.GetLyricsAsync("Cached Song", "Cached Artist");
            Assert.NotNull(result1);
            Assert.Equal("Cached Song", result1.TrackName);

            // Verify written to cache with key lyrics:cached song:cached artist
            var cachedJson = await cache.GetStringAsync("lyrics:cached song:cached artist");
            Assert.NotNull(cachedJson);
            Assert.Contains("Cached Song", cachedJson);

            // 2nd call: Hits cache directly, HTTP handler is NOT called again!
            var result2 = await service.GetLyricsAsync("Cached Song", "Cached Artist");
            Assert.NotNull(result2);
            Assert.Equal("Cached Song", result2.TrackName);
            mockHandler.Protected().Verify(
                "SendAsync",
                Times.Once(),
                ItExpr.IsAny<HttpRequestMessage>(),
                ItExpr.IsAny<CancellationToken>());
        }

        [Fact]
        public async Task LrcLibLyricsService_WhenNotFound_CachesEmptySentinel()
        {
            var mockHandler = new Mock<HttpMessageHandler>();
            mockHandler.Protected()
                .Setup<Task<HttpResponseMessage>>(
                    "SendAsync",
                    ItExpr.IsAny<HttpRequestMessage>(),
                    ItExpr.IsAny<CancellationToken>())
                .ReturnsAsync(new HttpResponseMessage
                {
                    StatusCode = HttpStatusCode.NotFound,
                    Content = new StringContent("Not found")
                });

            var httpClient = new HttpClient(mockHandler.Object)
            {
                BaseAddress = new Uri("https://lrclib.net/api/")
            };

            var loggerMock = new Mock<ILogger<LrcLibLyricsService>>();
            var memoryCacheOptions = Microsoft.Extensions.Options.Options.Create(new MemoryDistributedCacheOptions());
            IDistributedCache cache = new MemoryDistributedCache(memoryCacheOptions);

            var service = new LrcLibLyricsService(httpClient, loggerMock.Object, cache);

            // Call with nonexistent song
            var result = await service.GetLyricsAsync("NonExistent", "Unknown");
            Assert.Null(result);

            // Verify negative cache sentinel was written
            var cached = await cache.GetStringAsync("lyrics:nonexistent:unknown");
            Assert.Equal("__EMPTY__", cached);

            // Subsequent call returns null from cache without HTTP request (total calls remain 2: 1 get + 1 search from 1st call)
            var result2 = await service.GetLyricsAsync("NonExistent", "Unknown");
            Assert.Null(result2);
            mockHandler.Protected().Verify(
                "SendAsync",
                Times.Exactly(2),
                ItExpr.IsAny<HttpRequestMessage>(),
                ItExpr.IsAny<CancellationToken>());
        }
    }
}
