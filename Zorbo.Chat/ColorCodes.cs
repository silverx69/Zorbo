using System.Text;
using System.Text.RegularExpressions;

namespace Zorbo.Chat
{
    public enum ColorCode : byte
    {
        White = 0,
        Black = 1,
        Navy = 2,
        Green = 3,
        Red = 4,
        Maroon = 5,
        Purple = 6,
        Orange = 7,
        Yellow = 8,
        Lime = 9,
        Teal = 10,
        Aqua = 11,
        Blue = 12,
        Fuchsia = 13,
        Gray = 14,
        Silver = 15,
        None = 255,
    }

    public static partial class ColorCodes
    {
        static ColorCodes() {
            FormatNoLinks = new Regex(
                StripPattern + "|" + BuildEmotePattern(),
                RegexOptions.Singleline | RegexOptions.IgnoreCase | RegexOptions.Compiled);
            FormatRegex = new Regex(
                StripPattern + "|" + LinksPattern + "|" + BuildEmotePattern(),
                RegexOptions.Singleline | RegexOptions.IgnoreCase | RegexOptions.Compiled);
        }

        public static string ToColorCode(this string text) {
            if (string.IsNullOrEmpty(text))
                return string.Empty;

            int lastMatch = 0;
            var sb = new StringBuilder();

            Match match = ReadExpression().Match(text);
            while (match.Success) {
                sb.Append(text[lastMatch..match.Index]);
                lastMatch = match.Index + match.Length;
                sb.Append(Convert.ToChar(int.Parse(match.Groups[1].Value)));
                match = ReadExpression().Match(text, lastMatch);
            }
            sb.Append(text[lastMatch..]);
            return sb.ToString();
        }

        public static string ToReadableColor(this string text) {
            if (string.IsNullOrEmpty(text))
                return string.Empty;

            int lastMatch = 0;
            var sb = new StringBuilder();

            Match match = StripExpression().Match(text);
            while (match.Success) {
                sb.Append(text[lastMatch..match.Index]);
                lastMatch = match.Index + match.Length;
                sb.Append(string.Format("\u25A1{0}", (int)match.Value[0]));
                match = StripExpression().Match(text, lastMatch);
            }
            sb.Append(text[lastMatch..]);
            return sb.ToString();
        }

        public static string StripColor(this string text, bool allow_fg = false) {
            if (string.IsNullOrEmpty(text))
                return string.Empty;

            int lastMatch = 0;
            var sb = new StringBuilder();

            Match match = StripExpression().Match(text);
            while (match.Success) {
                sb.Append(text[lastMatch..match.Index]);
                lastMatch = match.Index + match.Length;
                switch (match.Value) {
                    case "\u0003": {
                        if (!allow_fg) {
                            Match cm = ColorExpression().Match(text, lastMatch);
                            if (cm.Success) {
                                lastMatch += cm.Value.Length;
                                break;
                            }
                            if (text.Length >= lastMatch + 2 && int.TryParse(text.AsSpan(lastMatch, 2), out _))
                                lastMatch += 2;
                        }
                        else sb.Append(match.Value);
                        break;
                    }
                    case "\u0005": {
                        Match cm = ColorExpression().Match(text, lastMatch);
                        if (cm.Success) {
                            lastMatch += cm.Value.Length;
                            break;
                        }
                        if (text.Length >= lastMatch + 2 && int.TryParse(text.AsSpan(lastMatch, 2), out _)) {
                            lastMatch += 2;
                        }
                        break;
                    }
                }
                match = StripExpression().Match(text, lastMatch);
            }
            sb.Append(text[lastMatch..]);
            return sb.ToString();
        }

        public static string ToHtmlColor(this int color) {
            return ((ColorCode)color).ToHtmlColor();
        }

        public static string ToHtmlColor(this ColorCode color) {
            return color switch {
                ColorCode.White => "#FFFFFF",
                ColorCode.Black => "#000000",
                ColorCode.Navy => "#000080",
                ColorCode.Green => "#008000",
                ColorCode.Red => "#FF0000",
                ColorCode.Maroon => "#800000",
                ColorCode.Purple => "#800080",
                ColorCode.Orange => "#FFA500",
                ColorCode.Yellow => "#FFFF00",
                ColorCode.Lime => "#00FF00",
                ColorCode.Teal => "#008080",
                ColorCode.Aqua => "#00FFFF",
                ColorCode.Blue => "#0000FF",
                ColorCode.Fuchsia => "#FF00FF",
                ColorCode.Gray => "#808080",
                ColorCode.Silver => "#C0C0C0",
                _ => string.Empty,
            };
        }

        private static string BuildEmotePattern() {
            var sb = new StringBuilder();
            foreach (var emote in Emoticons.Images)
                sb.AppendFormat("{0}|", Regex.Escape(emote.Key));
            sb.Remove(sb.Length - 1, 1);
            return sb.ToString();
        }

        const string ReadPattern = "(?:\u0002|\u25A1)(3|5|6|7|9)";
        const string StripPattern = "\u0003|\u0005|\u0006|\a|\t";
        const string ColorPattern = "\\G\\#[0-9a-fA-F]{6}(?:[0-9a-fA-F]{2})?";
        const string LinksPattern = "www\\.|https?://|ftps?://";
        const string LinkPattern = "\\G[a-z0-9.,_~()'!*:;@+&=?/#%-]+";
        const string YouTubePattern = "(?:https?://)?(?:www\\.)?(?:youtube\\.com/(?:watch\\?v=|v/)|youtu\\.be/)([a-z0-9_-]+)";

        static readonly Regex FormatRegex;
        static readonly Regex FormatNoLinks;

        public static Regex FormatExpression(bool allowLinks = true) {
            return allowLinks ? FormatRegex : FormatNoLinks;
        }

        [GeneratedRegex(LinkPattern, RegexOptions.Singleline | RegexOptions.IgnoreCase)]
        public static partial Regex LinkExpression();

        [GeneratedRegex(ColorPattern, RegexOptions.Singleline | RegexOptions.IgnoreCase)]
        public static partial Regex ColorExpression();

        [GeneratedRegex(YouTubePattern, RegexOptions.Singleline | RegexOptions.IgnoreCase)]
        public static partial Regex YouTubeExpression();

        [GeneratedRegex(ReadPattern, RegexOptions.Singleline | RegexOptions.IgnoreCase)]
        private static partial Regex ReadExpression();

        [GeneratedRegex(StripPattern, RegexOptions.Singleline | RegexOptions.IgnoreCase)]
        private static partial Regex StripExpression();
    }
}