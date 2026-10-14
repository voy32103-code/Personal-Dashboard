using MyPortfolio.Web.Infrastructure;
using Xunit;

namespace MyPortfolio.Tests
{
    public class CloudinaryUrlHelperTests
    {
        [Fact]
        public void ToOptimizedCloudinaryUrl_ForStandardCloudinaryUrl_InsertsOptimizationParameters()
        {
            var rawUrl = "https://res.cloudinary.com/mycloud/image/upload/v1712345678/portfolio/images/track1.jpg";
            
            var optimized400 = rawUrl.ToOptimizedCloudinaryUrl(400);
            Assert.Equal("https://res.cloudinary.com/mycloud/image/upload/f_auto,q_auto,w_400,c_fill/v1712345678/portfolio/images/track1.jpg", optimized400);

            var optimized800 = rawUrl.ToOptimizedCloudinaryUrl(800);
            Assert.Equal("https://res.cloudinary.com/mycloud/image/upload/f_auto,q_auto,w_800,c_fill/v1712345678/portfolio/images/track1.jpg", optimized800);
        }

        [Theory]
        [InlineData("https://cdn-icons-png.flaticon.com/512/174/174872.png")]
        [InlineData("/img/myimg.jpg")]
        [InlineData("https://images.unsplash.com/photo-123456")]
        public void ToOptimizedCloudinaryUrl_ForNonCloudinaryUrl_LeavesUrlUntouched(string originalUrl)
        {
            var result = originalUrl.ToOptimizedCloudinaryUrl(400);
            Assert.Equal(originalUrl, result);
        }

        [Fact]
        public void ToOptimizedCloudinaryUrl_WhenAlreadyHasTransformation_DoesNotDuplicate()
        {
            var alreadyOptimized = "https://res.cloudinary.com/mycloud/image/upload/f_auto,q_auto,w_400,c_fill/v1712345678/portfolio/images/track1.jpg";
            var result = alreadyOptimized.ToOptimizedCloudinaryUrl(400);
            Assert.Equal(alreadyOptimized, result);
        }

        [Theory]
        [InlineData(null, "")]
        [InlineData("", "")]
        [InlineData("   ", "   ")]
        public void ToOptimizedCloudinaryUrl_HandlesNullOrWhitespaceSafely(string? input, string expected)
        {
            var result = input.ToOptimizedCloudinaryUrl(400);
            Assert.Equal(expected, result);
        }
    }
}
