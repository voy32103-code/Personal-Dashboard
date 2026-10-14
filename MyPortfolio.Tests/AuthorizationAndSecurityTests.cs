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
using Microsoft.AspNetCore.Authorization;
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

        [Fact]
        public void XssPrevention_TitleAndArtist_EscapedProperlyAgainstScriptInjection()
        {
            // Arrange: Payload designed to break script tags and JS strings
            string maliciousTitle = @"Test</script><script>console.log(""XSS"")</script>\path\to\'file'";

            // The old flawed approach in Details.cshtml:
            string flawedRender = maliciousTitle.Replace("'", "\\'");
            // Notice: The flawed approach fails because </script> is untouched!
            Assert.Contains("</script>", flawedRender);

            // The secure approach: JsonSerializer / Json.Serialize
            string safeRender = System.Text.Json.JsonSerializer.Serialize(maliciousTitle);

            // Assert: Safe output does NOT contain raw </script> tag
            Assert.DoesNotContain("</script>", safeRender);
            Assert.DoesNotContain("<script>", safeRender);
            Assert.Contains(@"\u003C/script\u003E", safeRender);
            // Assert: Backslashes are safely escaped
            Assert.Contains(@"\\path\\to\\", safeRender);
        }
        [Fact]
        public async Task IndexModel_ToggleHeart_WhenAuthenticatedNonOwner_ReturnsForbidden()
        {
            // Arrange
            var options = CreateInMemoryOptions();
            using var context = new ApplicationDbContext(options);
            var item = new PortfolioItem { Id = 1, Title = "Song Index", IsFavorite = false };
            context.PortfolioItems.Add(item);
            await context.SaveChangesAsync();

            var cacheMock = new Mock<IDistributedCache>();
            var loggerMock = new Mock<ILogger<IndexModel>>();
            var authServiceMock = new Mock<IAuthorizationService>();
            
            // Mock authorization failure for "OwnerOnly"
            authServiceMock
                .Setup(a => a.AuthorizeAsync(It.IsAny<ClaimsPrincipal>(), It.IsAny<object?>(), "OwnerOnly"))
                .ReturnsAsync(AuthorizationResult.Failed());

            var pageModel = new IndexModel(context, cacheMock.Object, loggerMock.Object, authServiceMock.Object);

            var identity = new ClaimsIdentity(new[]
            {
                new Claim(ClaimTypes.NameIdentifier, "user-456"),
                new Claim(ClaimTypes.Email, "regular_user@example.com")
            }, "TestAuth");
            var principal = new ClaimsPrincipal(identity);

            var httpContext = new DefaultHttpContext();
            httpContext.User = principal;
            pageModel.PageContext = new PageContext { HttpContext = httpContext };

            // Act 1: Standard non-AJAX request
            var result = await pageModel.OnPostToggleHeartAsync(1);

            // Assert: Must return ForbidResult (HTTP 403)
            Assert.IsType<ForbidResult>(result);

            // Verify database state has not changed
            var itemInDb = await context.PortfolioItems.FindAsync(1);
            Assert.False(itemInDb!.IsFavorite);

            // Act 2: AJAX request
            httpContext.Request.Headers["X-Requested-With"] = "XMLHttpRequest";
            var ajaxResult = await pageModel.OnPostToggleHeartAsync(1);

            // Assert: Must return JsonResult with 403 Forbidden
            var jsonResult = Assert.IsType<JsonResult>(ajaxResult);
            Assert.Equal(StatusCodes.Status403Forbidden, jsonResult.StatusCode);

            // Verify database state remains unchanged
            Assert.False(itemInDb.IsFavorite);
        }

        [Fact]
        public async Task DetailsModel_ToggleHeart_WhenAuthenticatedNonOwner_ReturnsForbidden()
        {
            // Arrange
            var options = CreateInMemoryOptions();
            using var context = new ApplicationDbContext(options);
            var item = new PortfolioItem { Id = 1, Title = "Song Details", IsFavorite = false };
            context.PortfolioItems.Add(item);
            await context.SaveChangesAsync();

            var cacheMock = new Mock<IDistributedCache>();
            var loggerMock = new Mock<ILogger<DetailsModel>>();
            var authServiceMock = new Mock<IAuthorizationService>();

            authServiceMock
                .Setup(a => a.AuthorizeAsync(It.IsAny<ClaimsPrincipal>(), It.IsAny<object?>(), "OwnerOnly"))
                .ReturnsAsync(AuthorizationResult.Failed());

            var pageModel = new DetailsModel(context, cacheMock.Object, loggerMock.Object, authServiceMock.Object);

            var identity = new ClaimsIdentity(new[]
            {
                new Claim(ClaimTypes.NameIdentifier, "user-789"),
                new Claim(ClaimTypes.Email, "hacker@example.com")
            }, "TestAuth");
            var principal = new ClaimsPrincipal(identity);

            var httpContext = new DefaultHttpContext();
            httpContext.User = principal;
            pageModel.PageContext = new PageContext { HttpContext = httpContext };

            // Act 1: Standard request
            var result = await pageModel.OnPostToggleHeartAsync(1);

            // Assert: Must return ForbidResult (HTTP 403)
            Assert.IsType<ForbidResult>(result);

            // Verify database state has not changed
            var itemInDb = await context.PortfolioItems.FindAsync(1);
            Assert.False(itemInDb!.IsFavorite);

            // Act 2: AJAX request
            httpContext.Request.Headers["X-Requested-With"] = "XMLHttpRequest";
            var ajaxResult = await pageModel.OnPostToggleHeartAsync(1);

            // Assert: Must return JsonResult with 403 Forbidden
            var jsonResult = Assert.IsType<JsonResult>(ajaxResult);
            Assert.Equal(StatusCodes.Status403Forbidden, jsonResult.StatusCode);

            // Verify database state remains unchanged
            Assert.False(itemInDb.IsFavorite);
        }
    }
}
