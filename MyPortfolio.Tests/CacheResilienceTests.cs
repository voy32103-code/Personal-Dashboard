using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;
using Moq;
using MyPortfolio.Core.Entities;
using MyPortfolio.Infrastructure.Data;
using MyPortfolio.Web.Pages;
using StackExchange.Redis;
using Xunit;

namespace MyPortfolio.Tests
{
    public class CacheResilienceTests
    {
        private DbContextOptions<ApplicationDbContext> CreateInMemoryOptions()
        {
            return new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
                .Options;
        }

        [Fact]
        public async Task IndexPage_WhenDistributedCacheThrowsException_ShouldGracefullyFallbackToDatabase()
        {
            // Arrange
            var options = CreateInMemoryOptions();
            using (var context = new ApplicationDbContext(options))
            {
                context.PortfolioItems.Add(new PortfolioItem
                {
                    Id = 1,
                    Title = "Resilient Song",
                    Description = "Fallback Test",
                    CreatedDate = DateTime.UtcNow
                });
                await context.SaveChangesAsync();
            }

            // Simulate Redis failure: GetStringAsync throws RedisConnectionException
            var brokenCacheMock = new Mock<IDistributedCache>();
            brokenCacheMock
                .Setup(c => c.GetAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
                .Throws(new RedisConnectionException(ConnectionFailureType.UnableToConnect, "Simulated Redis outage"));

            var loggerMock = new Mock<ILogger<IndexModel>>();

            using var testContext = new ApplicationDbContext(options);
            var pageModel = new IndexModel(testContext, brokenCacheMock.Object, loggerMock.Object);
            pageModel.PageContext = new PageContext
            {
                ViewData = new Microsoft.AspNetCore.Mvc.ViewFeatures.ViewDataDictionary(
                    new Microsoft.AspNetCore.Mvc.ModelBinding.EmptyModelMetadataProvider(),
                    new Microsoft.AspNetCore.Mvc.ModelBinding.ModelStateDictionary())
            };

            // Act & Assert
            // When cache fails, the page should NOT throw an unhandled exception.
            // It should gracefully catch the cache error and load items from the database!
            // BUT currently IndexModel lines 43 does NOT catch RedisConnectionException outside its try/catch!
            var ex = await Record.ExceptionAsync(() => pageModel.OnGetAsync());

            // The test asserts that NO exception is thrown to the visitor
            Assert.Null(ex);
            Assert.NotEmpty(pageModel.Projects);
        }

        [Fact]
        public async Task ProfilePage_WhenDistributedCacheThrowsException_ShouldGracefullyFallback()
        {
            var options = CreateInMemoryOptions();
            var brokenCacheMock = new Mock<IDistributedCache>();
            brokenCacheMock
                .Setup(c => c.GetAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
                .Throws(new RedisConnectionException(ConnectionFailureType.UnableToConnect, "Simulated Redis outage"));

            var loggerMock = new Mock<ILogger<ProfileModel>>();
            using var testContext = new ApplicationDbContext(options);
            var pageModel = new ProfileModel(testContext, brokenCacheMock.Object, loggerMock.Object);

            var ex = await Record.ExceptionAsync(() => pageModel.OnGetAsync());
            Assert.Null(ex);
            Assert.NotEmpty(pageModel.Skills);
        }

        [Fact]
        public async Task DashboardPage_WhenDistributedCacheThrowsException_ShouldGracefullyFallbackToDatabase()
        {
            var options = CreateInMemoryOptions();
            var brokenCacheMock = new Mock<IDistributedCache>();
            brokenCacheMock
                .Setup(c => c.GetAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
                .Throws(new RedisConnectionException(ConnectionFailureType.UnableToConnect, "Simulated Redis outage"));

            var loggerMock = new Mock<ILogger<MyPortfolio.Web.Pages.Admin.DashboardModel>>();
            using var testContext = new ApplicationDbContext(options);
            var pageModel = new MyPortfolio.Web.Pages.Admin.DashboardModel(testContext, brokenCacheMock.Object, loggerMock.Object);

            var ex = await Record.ExceptionAsync(() => pageModel.OnGetAsync());
            Assert.Null(ex);
        }

        [Fact]
        public void DashboardModel_IpMasking_ProtectsVisitorPrivacy()
        {
            Assert.Equal("118.69.182.***", MyPortfolio.Web.Pages.Admin.DashboardModel.MaskIp("118.69.182.45"));
            Assert.Equal("Localhost", MyPortfolio.Web.Pages.Admin.DashboardModel.MaskIp("127.0.0.1"));
            Assert.Equal("Localhost", MyPortfolio.Web.Pages.Admin.DashboardModel.MaskIp("::1"));
            Assert.Equal("2001:db8:85a3::8a2e:370:****", MyPortfolio.Web.Pages.Admin.DashboardModel.MaskIp("2001:db8:85a3::8a2e:370:7334"));
            Assert.Equal("Unknown", MyPortfolio.Web.Pages.Admin.DashboardModel.MaskIp(null));
        }

        [Fact]
        public async Task DashboardModel_OnGetAsync_ResolvesMaskedLogsSafely()
        {
            var options = CreateInMemoryOptions();
            using (var initContext = new ApplicationDbContext(options))
            {
                initContext.DownloadLogs.Add(new DownloadLog
                {
                    Id = 1,
                    DownloadedAt = DateTime.UtcNow,
                    IPAddress = "118.69.182.45",
                    UserAgent = "Mozilla/5.0"
                });
                await initContext.SaveChangesAsync();
            }

            var cacheMock = new Mock<IDistributedCache>();
            var loggerMock = new Mock<ILogger<MyPortfolio.Web.Pages.Admin.DashboardModel>>();
            using var testContext = new ApplicationDbContext(options);
            var pageModel = new MyPortfolio.Web.Pages.Admin.DashboardModel(testContext, cacheMock.Object, loggerMock.Object);

            await pageModel.OnGetAsync();

            Assert.Single(pageModel.RecentLogs);
            Assert.Equal("118.69.182.***", pageModel.RecentLogs[0].DisplayIP);
            Assert.NotEmpty(pageModel.RecentLogs[0].Location);
        }
    }
}
