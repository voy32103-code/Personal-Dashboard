using System.Collections.Generic;
using MyPortfolio.Web.Infrastructure;
using Xunit;

namespace MyPortfolio.Tests
{
    public class LrcParserEdgeCasesTests
    {
        [Fact]
        public void Parse_WithThreeDigitMilliseconds_ShouldParseCorrectly()
        {
            // Standard format from Spotify and LRCLIB APIs
            var lrc = "[01:23.456] Dòng nhạc với 3 chữ số mili giây";
            var result = LrcParser.Parse(lrc);

            Assert.Single(result);
            Assert.Equal(83.456, result[0].Time, 3);
            Assert.Equal("Dòng nhạc với 3 chữ số mili giây", result[0].Text);
        }

        [Fact]
        public void Parse_WithMetadataTags_ShouldIgnoreMetadata()
        {
            var lrc = @"[ti:Shape of You]
[ar:Ed Sheeran]
[al:Divide]
[by:voy32103]
[00:05.12]The club isn't the best place to find a lover";

            var result = LrcParser.Parse(lrc);

            Assert.Single(result);
            Assert.Equal(5.12, result[0].Time, 2);
            Assert.Equal("The club isn't the best place to find a lover", result[0].Text);
        }

        [Fact]
        public void Parse_WithWhitespaceAroundTimestamps_ShouldParseCorrectly()
        {
            var lrc = "   [00:10.50]   Whitespace padded line   ";
            var result = LrcParser.Parse(lrc);

            Assert.Single(result);
            Assert.Equal(10.50, result[0].Time, 2);
            Assert.Equal("Whitespace padded line", result[0].Text);
        }

        [Fact]
        public void Parse_MixedTwoAndThreeDigitsAndMetadataTags_ShouldHandleAllAccurately()
        {
            var lrc = @"[ti:Sample Title]
[ar:Sample Artist]
[by:Lyricist]
[01:23.45] Hai chữ số mili giây
[01:23.456] Ba chữ số mili giây";

            var result = LrcParser.Parse(lrc);

            Assert.Equal(2, result.Count);
            // First line: 1m 23.45s = 83.45s
            Assert.Equal(83.45, result[0].Time, 2);
            Assert.Equal("Hai chữ số mili giây", result[0].Text);

            // Second line: 1m 23.456s = 83.456s
            Assert.Equal(83.456, result[1].Time, 3);
            Assert.Equal("Ba chữ số mili giây", result[1].Text);
        }
    }
}
