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
using MyPortfolio.Web.Infrastructure;
using Microsoft.Extensions.Caching.Memory;
using MyPortfolio.Web.Pages.Portfolio;
using System.Text.Json;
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

        [Theory]
        [InlineData("127.0.0.1", true)]
        [InlineData("::1", true)]
        [InlineData("10.0.0.1", true)]
        [InlineData("10.255.255.255", true)]
        [InlineData("192.168.0.1", true)]
        [InlineData("192.168.255.254", true)]
        [InlineData("172.16.0.1", true)]
        [InlineData("172.24.10.5", true)]
        [InlineData("172.31.255.255", true)]
        [InlineData("169.254.0.1", true)]
        [InlineData("169.254.169.254", true)]
        [InlineData("fe80::1", true)]
        [InlineData("::ffff:192.168.1.1", true)]
        [InlineData("172.15.255.255", false)]
        [InlineData("172.32.0.1", false)]
        [InlineData("8.8.8.8", false)]
        [InlineData("1.1.1.1", false)]
        [InlineData("118.69.182.45", false)]
        public void DashboardModel_PrivateIpDetection_RecognizesAllInternalRanges(string ip, bool expectedInternal)
        {
            var isInternal = MyPortfolio.Web.Pages.Admin.DashboardModel.IsInternalOrPrivateIp(ip);
            Assert.Equal(expectedInternal, isInternal);
        }

        [Theory]
        [InlineData("118.69.182.45", "118.69.182.0")]
        [InlineData("1.1.1.1", "1.1.1.0")]
        [InlineData("2001:db8:85a3::8a2e:370:7334", "2001:db8:85a3::")]
        [InlineData("::ffff:118.69.182.45", "118.69.182.0")]
        public void DashboardModel_GetAnonymizedSubnetIp_ZeroesOutSubnetBits(string ip, string expectedSubnet)
        {
            var anonymized = MyPortfolio.Web.Pages.Admin.DashboardModel.GetAnonymizedSubnetIp(ip);
            Assert.Equal(expectedSubnet, anonymized);
        }

        [Fact]
        public void CacheCircuitBreaker_StartsClosed_TripsToOpenAfterThreshold_AndRecovers()
        {
            // Arrange: Breaker with threshold 3 failures, short break duration of 50ms for testing
            var breaker = new CacheCircuitBreaker(failureThreshold: 3, breakDuration: TimeSpan.FromMilliseconds(50));

            // Initial state: Closed, CanExecute is true
            Assert.Equal(CircuitState.Closed, breaker.State);
            Assert.True(breaker.CanExecute());

            // 1st failure: still Closed
            breaker.RecordFailure();
            Assert.Equal(CircuitState.Closed, breaker.State);
            Assert.True(breaker.CanExecute());

            // 2nd failure: still Closed
            breaker.RecordFailure();
            Assert.Equal(CircuitState.Closed, breaker.State);
            Assert.True(breaker.CanExecute());

            // 3rd failure: trips to OPEN!
            breaker.RecordFailure();
            Assert.Equal(CircuitState.Open, breaker.State);
            Assert.False(breaker.CanExecute());

            // Execution is blocked while Open
            Assert.False(breaker.CanExecute());

            // Wait for break duration to elapse (> 50ms)
            Thread.Sleep(60);

            // After duration elapses: CanExecute transitions state to HalfOpen
            Assert.True(breaker.CanExecute());
            Assert.Equal(CircuitState.HalfOpen, breaker.State);

            // If probe succeeds: transitions back to Closed
            breaker.RecordSuccess();
            Assert.Equal(CircuitState.Closed, breaker.State);
            Assert.Equal(0, breaker.ConsecutiveFailures);
            Assert.True(breaker.CanExecute());
        }

        [Fact]
        public void CacheCircuitBreaker_WhenHalfOpenFails_TripsBackToOpen()
        {
            var breaker = new CacheCircuitBreaker(failureThreshold: 2, breakDuration: TimeSpan.FromMilliseconds(30));

            breaker.RecordFailure();
            breaker.RecordFailure();
            Assert.Equal(CircuitState.Open, breaker.State);

            Thread.Sleep(40);
            Assert.True(breaker.CanExecute());
            Assert.Equal(CircuitState.HalfOpen, breaker.State);

            // Probe fails
            breaker.RecordFailure();
            Assert.Equal(CircuitState.Open, breaker.State);
            Assert.False(breaker.CanExecute());
        }

        [Fact]
        public async Task SafeGetStringAsync_WhenCircuitIsOpen_BypassesCacheProviderDirectly()
        {
            // Reset global breaker
            SafeCacheExtensions.CircuitBreaker.Reset();

            var cacheMock = new Mock<IDistributedCache>();
            cacheMock
                .Setup(c => c.GetAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
                .ThrowsAsync(new RedisConnectionException(ConnectionFailureType.UnableToConnect, "Simulated down"));

            // 3 consecutive failures to trip global breaker
            await cacheMock.Object.SafeGetStringAsync("k1");
            await cacheMock.Object.SafeGetStringAsync("k2");
            await cacheMock.Object.SafeGetStringAsync("k3");

            Assert.Equal(CircuitState.Open, SafeCacheExtensions.CircuitBreaker.State);

            // Reset mock invocation counter to verify no further calls are made to IDistributedCache
            cacheMock.Invocations.Clear();

            // Next call should immediately return null WITHOUT calling cacheMock.GetAsync
            var result = await cacheMock.Object.SafeGetStringAsync("k4");
            Assert.Null(result);
            cacheMock.Verify(c => c.GetAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);

            // Clean up
            SafeCacheExtensions.CircuitBreaker.Reset();
        }

        [Fact]
        public async Task VersionKey_CacheInvalidation_WhenSongModifiedOrDeleted_SearchResultsDoNotReturnStaleData()
        {
            // Arrange: Real In-Memory database and MemoryDistributedCache
            var options = CreateInMemoryOptions();
            var memoryCacheOptions = Microsoft.Extensions.Options.Options.Create(new MemoryDistributedCacheOptions());
            IDistributedCache cache = new MemoryDistributedCache(memoryCacheOptions);
            var loggerMock = new Mock<ILogger<IndexModel>>();
            var deleteLoggerMock = new Mock<ILogger<DeleteModel>>();

            using (var initContext = new ApplicationDbContext(options))
            {
                initContext.PortfolioItems.Add(new PortfolioItem
                {
                    Id = 10,
                    Title = "MCK Hit Song",
                    Description = "Original Version",
                    CreatedDate = DateTime.UtcNow
                });
                await initContext.SaveChangesAsync();
            }

            // Step 1: User searches for "MCK" on Index page
            using (var testContext1 = new ApplicationDbContext(options))
            {
                var indexModel = new IndexModel(testContext1, cache, loggerMock.Object)
                {
                    SearchString = "MCK",
                    PageContext = new PageContext
                    {
                        ViewData = new Microsoft.AspNetCore.Mvc.ViewFeatures.ViewDataDictionary(
                            new Microsoft.AspNetCore.Mvc.ModelBinding.EmptyModelMetadataProvider(),
                            new Microsoft.AspNetCore.Mvc.ModelBinding.ModelStateDictionary())
                    }
                };
                await indexModel.OnGetAsync();

                Assert.Single(indexModel.Projects);
                Assert.Equal("MCK Hit Song", indexModel.Projects[0].Title);
            }

            // Step 2: Verify that the search result is now cached in cache
            var v1Key = CacheKeys.HomeProjects("normal", "mck", 1);
            var cachedJson = await cache.GetStringAsync(v1Key);
            Assert.NotNull(cachedJson);
            Assert.Contains("MCK Hit Song", cachedJson);

            // Step 3: Admin deletes or edits the song using DeleteModel
            var uploadServiceMock = new Mock<IFileUploadService>();
            using (var testContext2 = new ApplicationDbContext(options))
            {
                var deleteModel = new DeleteModel(testContext2, deleteLoggerMock.Object, cache, uploadServiceMock.Object)
                {
                    PageContext = new PageContext
                    {
                        ViewData = new Microsoft.AspNetCore.Mvc.ViewFeatures.ViewDataDictionary(
                            new Microsoft.AspNetCore.Mvc.ModelBinding.EmptyModelMetadataProvider(),
                            new Microsoft.AspNetCore.Mvc.ModelBinding.ModelStateDictionary())
                    }
                };
                await deleteModel.OnPostAsync(10); // Deletes song and increments version key!
            }

            // Verify item was deleted from DB
            using (var verifyContext = new ApplicationDbContext(options))
            {
                var itemInDb = await verifyContext.PortfolioItems.FindAsync(10);
                Assert.Null(itemInDb);
            }

            // Verify version key was incremented to 2
            var newVersion = await cache.GetHomeProjectsVersionAsync();
            Assert.Equal(2, newVersion);

            // Step 4: User searches for "MCK" again on Index page
            using (var testContext3 = new ApplicationDbContext(options))
            {
                var indexModelAfterDelete = new IndexModel(testContext3, cache, loggerMock.Object)
                {
                    SearchString = "MCK",
                    PageContext = new PageContext
                    {
                        ViewData = new Microsoft.AspNetCore.Mvc.ViewFeatures.ViewDataDictionary(
                            new Microsoft.AspNetCore.Mvc.ModelBinding.EmptyModelMetadataProvider(),
                            new Microsoft.AspNetCore.Mvc.ModelBinding.ModelStateDictionary())
                    }
                };
                await indexModelAfterDelete.OnGetAsync();

                // Crucial Assertion: Stale cached data is NOT returned! Search result is empty!
                Assert.Empty(indexModelAfterDelete.Projects);
            }
        }

        [Fact]
        public async Task ProfilePage_CachesUserEntity_AndInvalidatesOnCvDownload()
        {
            var options = CreateInMemoryOptions();
            var memoryCacheOptions = Microsoft.Extensions.Options.Options.Create(new MemoryDistributedCacheOptions());
            IDistributedCache cache = new MemoryDistributedCache(memoryCacheOptions);
            var loggerMock = new Mock<ILogger<ProfileModel>>();

            using (var initContext = new ApplicationDbContext(options))
            {
                initContext.Users.Add(new User
                {
                    Id = 1,
                    Name = "VÕ HƯNG YÊN",
                    Summary = "Full-Stack Dev",
                    CvDownloadCount = 5
                });
                await initContext.SaveChangesAsync();
            }

            // Step 1: First OnGetAsync queries DB and writes to cache
            using (var testContext1 = new ApplicationDbContext(options))
            {
                var profileModel = new ProfileModel(testContext1, cache, loggerMock.Object);
                await profileModel.OnGetAsync();

                Assert.Equal("VÕ HƯNG YÊN", profileModel.FullName);
            }

            // Verify User is now cached
            var cachedUserJson = await cache.GetStringAsync(CacheKeys.ProfileUser);
            Assert.NotNull(cachedUserJson);
            var deserializedUser = JsonSerializer.Deserialize<User>(cachedUserJson);
            Assert.NotNull(deserializedUser);
            Assert.Equal("VÕ HƯNG YÊN", deserializedUser.Name);

            // Step 2: Download CV triggers invalidation
            using (var testContext2 = new ApplicationDbContext(options))
            {
                var profileModel2 = new ProfileModel(testContext2, cache, loggerMock.Object);
                await profileModel2.OnPostDownloadCvAsync();
            }

            // Verify cache key was invalidated
            var cachedAfterDownload = await cache.GetStringAsync(CacheKeys.ProfileUser);
            Assert.Null(cachedAfterDownload);
        }

        [Fact]
        public async Task DashboardModel_AggregatesSongsAndCachesAnalytics()
        {
            var options = CreateInMemoryOptions();
            var memoryCacheOptions = Microsoft.Extensions.Options.Options.Create(new MemoryDistributedCacheOptions());
            IDistributedCache cache = new MemoryDistributedCache(memoryCacheOptions);
            var loggerMock = new Mock<ILogger<MyPortfolio.Web.Pages.Admin.DashboardModel>>();

            using (var initContext = new ApplicationDbContext(options))
            {
                initContext.PortfolioItems.AddRange(
                    new PortfolioItem { Id = 1, Title = "Song A", PlayCount = 10, CreatedDate = DateTime.UtcNow },
                    new PortfolioItem { Id = 2, Title = "Song B", PlayCount = 25, CreatedDate = DateTime.UtcNow }
                );
                initContext.DownloadLogs.Add(new DownloadLog
                {
                    Id = 1,
                    DownloadedAt = DateTime.UtcNow,
                    IPAddress = "127.0.0.1",
                    UserAgent = "TestAgent"
                });
                await initContext.SaveChangesAsync();
            }

            // Step 1: OnGetAsync computes and caches both stats and analytics
            using (var testContext = new ApplicationDbContext(options))
            {
                var dashboard = new MyPortfolio.Web.Pages.Admin.DashboardModel(testContext, cache, loggerMock.Object);
                await dashboard.OnGetAsync();

                Assert.Equal(2, dashboard.TotalSongs);
                Assert.Equal(35, dashboard.TotalPlays);
                Assert.Equal(1, dashboard.TotalDownloads);
            }

            // Verify analytics is cached in Redis
            var cachedAnalyticsJson = await cache.GetStringAsync(CacheKeys.DashboardAnalytics);
            Assert.NotNull(cachedAnalyticsJson);
            Assert.Contains("\"TotalDownloads\":1", cachedAnalyticsJson);

            // Verify song stats is cached in Redis
            var cachedStatsJson = await cache.GetStringAsync(CacheKeys.DashboardStats);
            Assert.NotNull(cachedStatsJson);
            Assert.Contains("\"TotalSongs\":2", cachedStatsJson);
            Assert.Contains("\"TotalPlays\":35", cachedStatsJson);
        }
    }
}
