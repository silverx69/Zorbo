using System.Text;

namespace Zorbo.Tests.Core
{
    public class Base64Tests
    {
        [Theory]
        [InlineData("")]
        [InlineData("f")]
        [InlineData("fo")]
        [InlineData("foo")]
        [InlineData("foob")]
        [InlineData("fooba")]
        [InlineData("foobar")]
        [InlineData("Hello, Zorbo! 🌍")]
        public void Base64_StandardRoundTrip_Succeeds(string text) {
            byte[] input = Encoding.UTF8.GetBytes(text);

            string encoded = input.ToBase64String();
            byte[] decoded = encoded.FromBase64String();

            Assert.Equal(Convert.ToBase64String(input), encoded);
            Assert.Equal(input, decoded);
        }

        [Theory]
        [InlineData(0)] // len % 4 == 0 (no padding)
        [InlineData(1)] // len % 4 == 2 ("==" stripped)
        [InlineData(2)] // len % 4 == 3 ("=" stripped)
        [InlineData(3)] // len % 4 == 0 (no padding)
        [InlineData(4)]
        [InlineData(5)]
        [InlineData(64)]
        [InlineData(255)]
        public void Base64URI_ByteArrayRoundTrip_AllPaddingCases(int length) {
            byte[] input = new byte[length];
            for (int i = 0; i < length; i++)
                input[i] = (byte)((i * 37 + 251) & 0xFF);

            string uriEncoded = input.ToBase64URIString();

            Assert.DoesNotContain("=", uriEncoded);
            Assert.DoesNotContain("+", uriEncoded);
            Assert.DoesNotContain("/", uriEncoded);
            Assert.DoesNotContain("\\", uriEncoded);

            byte[] decoded = uriEncoded.FromBase64URIString();
            Assert.Equal(input, decoded);
        }

        [Fact]
        public void Base64URI_ReplacesPlusAndSlashCharacters() {
            byte[] data = [0xFB, 0xEF, 0xBE, 0xFF, 0xFF, 0xFF, 0xFB];
            string std = data.ToBase64String();
            Assert.Equal("++++////+w==", std);

            string uri = data.ToBase64URIString();
            Assert.Equal("----____-w", uri);
            Assert.Equal(std.ToBase64URIString(), uri);

            byte[] roundTrip = uri.FromBase64URIString();
            Assert.Equal(data, roundTrip);
        }

        [Fact]
        public void ToBase64URIString_String_ReplacesBackslashWithDot() {
            string transformed = @"ab+cd/ef\gh==".ToBase64URIString();
            Assert.Equal("ab-cd_ef.gh", transformed);
        }

        [Theory]
        [InlineData("a")]     // length 1 -> len % 4 == 1
        [InlineData("abcde")] // length 5 -> len % 4 == 1
        public void FromBase64URIString_InvalidLengthMod4Equals1_ThrowsException(string invalid) {
            var ex = Assert.Throws<Exception>(() => invalid.FromBase64URIString());
            Assert.Contains("Base64", ex.Message);
        }

        [Fact]
        public void FromBase64String_InvalidCharacters_ThrowsFormatException() {
            Assert.Throws<FormatException>(() => "not valid base64!!!".FromBase64String());
        }

        [Fact]
        public void ToBase64String_NullInput_ThrowsArgumentNullException() {
            byte[] input = null;
            Assert.Throws<ArgumentNullException>(() => input.ToBase64String());
        }
    }
}
