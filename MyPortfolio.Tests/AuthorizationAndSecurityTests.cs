using System;
using System.Security.Claims;
using System.Security.Principal;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;
using Moq;
using MyPortfolio.Core.Entities;
using MyPortfolio.Infrastructure.Data;
using MyPortfolio.Web.Pages;
using MyPortfolio.Web.Pages.Portfolio;
using Xunit;

namespace MyPortfolio.Tests
{
    public class AuthorizationAndSecurityTests
    {
        private DbContextOptions<ApplicationDbContext> CreateInMemoryOptions()
        {
            return new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
                .Options;
        }

        [Fact]
        public async Task ToggleHeart_WhenUserIdentityIsNull_ShouldRejectUnauthenticatedUser()
        {
            // Arrange: Setup context with 1 item
            var options = CreateInMemoryOptions();
            using var context = new ApplicationDbContext(options);
            var item = new PortfolioItem { Id = 1, Title = "Song A", IsFavorite = false };
            context.PortfolioItems.Add(item);
            await context.SaveChangesAsync();

            var cacheMock = new Mock<IDistributedCache>();
            var loggerMock = new Mock<ILogger<DetailsModel>>();
            var pageModel = new DetailsModel(context, cacheMock.Object, loggerMock.Object);

            // User with null Identity (anonymous visitor without authenticated identity)
            var httpContext = new DefaultHttpContext();
            httpContext.User = new ClaimsPrincipal(); // ClaimsPrincipal with no identities, so User.Identity is null
            pageModel.PageContext = new PageContext
            {
                HttpContext = httpContext
            };

            // Act: Attempt to toggle heart
            var result = await pageModel.OnPostToggleHeartAsync(1);

            // Assert: Must return ChallengeResult (rejecting anonymous user)
            // BUG REPRODUCTION: In DetailsModel line 54:
            // "if (!User.Identity?.IsAuthenticated ?? false)"
            // When User.Identity is null, User.Identity?.IsAuthenticated is (bool?)null.
            // !(bool?)null is (bool?)null.
            // (bool?)null ?? false evaluates to FALSE!
            // Therefore, the guard fails, and the item's IsFavorite is toggled by an anonymous user!
            Assert.IsType<ChallengeResult>(result);
        }

        [Fact]
        public void CSharpNullableBool_InversionBug_Demonstration()
        {
            // Demonstration of the C# 3-valued boolean logic flaw:
            IIdentity? nullIdentity = null;
            bool? isAuthenticated = nullIdentity?.IsAuthenticated; // null

            // The flawed logic used in Details.cshtml.cs:
            bool flawedResult = !isAuthenticated ?? false;

            // Notice that flawedResult is FALSE!
            Assert.False(flawedResult);

            // The correct check:
            bool correctCheck = nullIdentity?.IsAuthenticated != true;
            Assert.True(correctCheck);
        }

        [Fact]
        public async Task IndexModel_ToggleHeart_WhenUserNotAuthenticated_ShouldRejectUnauthorized()
        {
            // Arrange
            var options = CreateInMemoryOptions();
            using var context = new ApplicationDbContext(options);
            var item = new PortfolioItem { Id = 1, Title = "Song Index", IsFavorite = false };
            context.PortfolioItems.Add(item);
            await context.SaveChangesAsync();

            var cacheMock = new Mock<IDistributedCache>();
            var loggerMock = new Mock<ILogger<IndexModel>>();
            var pageModel = new IndexModel(context, cacheMock.Object, loggerMock.Object);

            var httpContext = new DefaultHttpContext();
            httpContext.User = new ClaimsPrincipal(); // Anonymous visitor
            pageModel.PageContext = new PageContext
            {
                HttpContext = httpContext
            };

            // Act
            var result = await pageModel.OnPostToggleHeartAsync(1);

            // Assert: Should NOT allow anonymous toggling of favorite
            // Expect ChallengeResult or JsonResult with error/401
            Assert.True(result is ChallengeResult || (result is JsonResult jr && jr.StatusCode == StatusCodes.Status401Unauthorized) || (result is JsonResult jr2 && jr2.Value?.ToString()?.Contains("Bạn cần đăng nhập") == true));
            // Verify item was NOT toggled
            var reloadedItem = await context.PortfolioItems.FindAsync(1);
            Assert.False(reloadedItem!.IsFavorite);
        }
    }
}
