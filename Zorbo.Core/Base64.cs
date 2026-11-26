namespace Zorbo
{
    public static class Base64
    {
        public static string ToBase64String(this byte[] input) {
            return Convert.ToBase64String(input);
        }

        public static string ToBase64URIString(this byte[] input) {
            return ToBase64URIString(ToBase64String(input));
        }

        public static string ToBase64URIString(this string base64Input) {
            return base64Input
                .TrimEnd('=')
                .Replace('+', '-')
                .Replace('/', '_')
                .Replace('\\', '.');
        }

        public static byte[] FromBase64String(this string input) {
            return Convert.FromBase64String(input);
        }

        public static byte[] FromBase64URIString(this string base64Input) {
            string tmp = base64Input
                .Replace('-', '+')
                .Replace('_', '/')
                .Replace('.', '\\');

            switch (tmp.Length % 4) {
                case 0: break;
                case 2: tmp += "=="; break;
                case 3: tmp += "="; break;
                default: throw new Exception("Base64 string not in the correct format.");
            }
            return FromBase64String(tmp);
        }
    }
}
