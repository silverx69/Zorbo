using Zorbo.Chat;

namespace Zorbo.Tests.Chat
{
    public class ColorCodesAndEmoticonsTests
    {
        [Fact]
        public void ToColorCode_And_ToReadableColor_RoundTripAllControlCodes() {
            // Mirrors ChatInput.razor usage: \u00023 (fg), \u00025 (bg), \u00026 (bold), \u00027 (underline), \u00029 (italic)
            string stxInput = "\u00026Bold\u00026 \u00029Italic\u00029 \u00027Under\u00027 \u00023#FF0000Red \u00025#00FF00Bg";
            string encoded = stxInput.ToColorCode();

            Assert.Equal("\u0006Bold\u0006 \tItalic\t \aUnder\a \u0003#FF0000Red \u0005#00FF00Bg", encoded);

            string readable = encoded.ToReadableColor();
            Assert.Equal("\u25A16Bold\u25A16 \u25A19Italic\u25A19 \u25A17Under\u25A17 \u25A13#FF0000Red \u25A15#00FF00Bg", readable);

            // Round-trip back from readable (\u25A1 prefix)
            Assert.Equal(encoded, readable.ToColorCode());

            // Null and empty inputs
            Assert.Equal(string.Empty, ((string)null).ToColorCode());
            Assert.Equal(string.Empty, string.Empty.ToColorCode());
            Assert.Equal(string.Empty, ((string)null).ToReadableColor());
            Assert.Equal(string.Empty, string.Empty.ToReadableColor());
        }

        [Fact]
        public void StripColor_HandlesHex6Hex8TwoDigitColorCodesFormattingAndAllowForeground() {
            // 6-digit hex, 8-digit hex with alpha, 2-digit ColorCode index, and bold/underline/italic toggles
            string formatted = "\u0006\u0003#FF00AAHello\u0006 \u0005#112233FFWorld \u000304Red \u000512Blue \aU\tI";

            Assert.Equal("Hello World Red Blue UI", formatted.StripColor(allow_fg: false));

            // When allow_fg is true, foreground markers + color codes are preserved while bg/style codes are stripped
            string keepFg = "\u0006\u0003#FF0000\u0005#00FF00Hello\u0006".StripColor(allow_fg: true);
            Assert.Equal("\u0003#FF0000Hello", keepFg);

            // Color-only message strips to empty string (used by ChatInput.razor before sending)
            Assert.Equal(string.Empty, "\u0003#AABBCC\u0005#112233\u0006\a\t".StripColor());

            Assert.Equal(string.Empty, ((string)null).StripColor());
            Assert.Equal(string.Empty, string.Empty.StripColor());
        }

        [Theory]
        [InlineData(ColorCode.White, "#FFFFFF")]
        [InlineData(ColorCode.Black, "#000000")]
        [InlineData(ColorCode.Navy, "#000080")]
        [InlineData(ColorCode.Green, "#008000")]
        [InlineData(ColorCode.Red, "#FF0000")]
        [InlineData(ColorCode.Maroon, "#800000")]
        [InlineData(ColorCode.Purple, "#800080")]
        [InlineData(ColorCode.Orange, "#FFA500")]
        [InlineData(ColorCode.Yellow, "#FFFF00")]
        [InlineData(ColorCode.Lime, "#00FF00")]
        [InlineData(ColorCode.Teal, "#008080")]
        [InlineData(ColorCode.Aqua, "#00FFFF")]
        [InlineData(ColorCode.Blue, "#0000FF")]
        [InlineData(ColorCode.Fuchsia, "#FF00FF")]
        [InlineData(ColorCode.Gray, "#808080")]
        [InlineData(ColorCode.Silver, "#C0C0C0")]
        [InlineData(ColorCode.None, "")]
        public void ToHtmlColor_MapsAllColorCodesAndIntOverload(ColorCode code, string expectedHex) {
            Assert.Equal(expectedHex, code.ToHtmlColor());
            Assert.Equal(expectedHex, ((int)code).ToHtmlColor());
        }

        [Fact]
        public void RegexExpressions_MatchExpectedFormattingLinksColorsEmotesAndYouTubeIds() {
            // Mirrors FormatText.razor token parsing
            string msg = "Hi :) check https://zorbo.example.com/path?a=1&b=2 and www.test.org!";

            var withLinks = ColorCodes.FormatExpression(allowLinks: true).Matches(msg);
            Assert.Equal([":)", "https://", "www."], [.. withLinks.Select(m => m.Value)]);

            var linkTail = ColorCodes.LinkExpression().Match(msg, withLinks[1].Index + withLinks[1].Length);
            Assert.True(linkTail.Success);
            Assert.Equal("zorbo.example.com/path?a=1&b=2", linkTail.Value);

            var noLinks = ColorCodes.FormatExpression(allowLinks: false).Matches(msg);
            Assert.Equal([":)"], [.. noLinks.Select(m => m.Value)]);

            // ColorExpression uses \G (must match at start position)
            string colorSample = "xx#1a2B3cFF rest";
            Assert.False(ColorCodes.ColorExpression().IsMatch(colorSample, 0));
            var cm = ColorCodes.ColorExpression().Match(colorSample, 2);
            Assert.True(cm.Success);
            Assert.Equal("#1a2B3cFF", cm.Value);

            // YouTubeExpression
            var yt1 = ColorCodes.YouTubeExpression().Match("https://www.youtube.com/watch?v=dQw4w9WgXcQ");
            var yt2 = ColorCodes.YouTubeExpression().Match("https://youtu.be/abc_123-XYZ");
            Assert.True(yt1.Success);
            Assert.Equal("dQw4w9WgXcQ", yt1.Groups[1].Value);
            Assert.True(yt2.Success);
            Assert.Equal("abc_123-XYZ", yt2.Groups[1].Value);
        }

        [Fact]
        public void Emoticons_LookupIsCaseInsensitive_AndBuildsSharedAssetUris() {
            Assert.NotNull(Emoticons.Images);
            Assert.NotEmpty(Emoticons.Images);

            var smile = Emoticons.Get(":)");
            Assert.NotNull(smile);
            Assert.Equal(":)", smile.ToString());
            Assert.Equal("img/emotes/smile.gif", smile.Image);
            Assert.Contains("happy", smile.Names);

            var grinLower = Emoticons.Get(":d");
            var grinUpper = Emoticons.Get(":D");
            Assert.Same(grinUpper, grinLower);

            Assert.Equal("_content/Zorbo.UI.Shared/img/emotes/heart.gif", Emoticons.GetURI("(l)"));
            Assert.Null(Emoticons.Get(":nonexistent:"));
            Assert.Null(Emoticons.GetURI(":nonexistent:"));

            var custom = new Emoticon(":z:", "img/z.png", "zorbo", "logo");
            Assert.Equal(":z:", custom.Key);
            Assert.Equal("img/z.png", custom.Image);
            Assert.Equal(["zorbo", "logo"], custom.Names);
            Assert.Equal(":z:", custom.ToString());
        }
    }
}
