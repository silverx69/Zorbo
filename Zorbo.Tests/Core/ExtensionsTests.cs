using System.Net;
using System.Net.Sockets;
using System.Security;
using System.Text;

namespace Zorbo.Tests.Core
{
    public class ExtensionsTests
    {
        #region EndPointExtensions

        [Fact]
        public void EndPoint_ToUri_IPv4EndPoint_FormatsCorrectly() {
            var ipEp = new IPEndPoint(IPAddress.Parse("127.0.0.1"), 8080);
            EndPoint genericEp = ipEp;

            Uri uri1 = ipEp.ToUri("wss");
            Uri uri2 = genericEp.ToUri("tcps");

            Assert.Equal("wss://127.0.0.1:8080/", uri1.ToString());
            Assert.Equal("127.0.0.1", uri1.Host);
            Assert.Equal(8080, uri1.Port);
            Assert.Equal("tcps://127.0.0.1:8080/", uri2.ToString());
        }

        [Fact]
        public void EndPoint_ToUri_IPv6EndPoint_FormatsBracketedHost() {
            var ipv6Ep = new IPEndPoint(IPAddress.IPv6Loopback, 9999);
            EndPoint genericEp = ipv6Ep;

            Uri uri1 = ipv6Ep.ToUri("wss");
            Uri uri2 = genericEp.ToUri("ws");

            Assert.Equal("wss", uri1.Scheme);
            Assert.Equal("[::1]", uri1.Host);
            Assert.Equal(9999, uri1.Port);
            Assert.Equal("ws://[::1]:9999/", uri2.ToString());
        }

        [Fact]
        public void EndPoint_ToUri_DnsEndPoint_FormatsHostAndPort() {
            var dnsEp = new DnsEndPoint("chat.example.com", 443);
            EndPoint genericEp = dnsEp;

            Uri uri1 = dnsEp.ToUri("wss");
            Uri uri2 = genericEp.ToUri("tcps");

            Assert.Equal("wss", uri1.Scheme);
            Assert.Equal("chat.example.com", uri1.Host);
            Assert.Equal(443, uri1.Port);
            Assert.Equal("tcps://chat.example.com:443/", uri2.ToString());
        }

        #endregion

        #region EnumerableExtensions

        [Fact]
        public void Enumerable_ForEach_ExecutesActionInOrder() {
            var source = new[] { 1, 2, 3, 4 };
            var visited = new List<int>();

            source.ForEach(x => visited.Add(x * 10));

            Assert.Equal([10, 20, 30, 40], visited);
        }

        [Fact]
        public void Enumerable_ForEach_EmptySequence_NeverInvokesAction() {
            bool called = false;
            Array.Empty<string>().ForEach(_ => called = true);
            Assert.False(called);
        }

        #endregion

        #region SocketExtensions

        [Fact]
        public void SocketExtensions_CreateTcp_SetsStreamTcpAndNoDelay() {
            using var socket = SocketExtensions.CreateTcp();
            Assert.Equal(SocketType.Stream, socket.SocketType);
            Assert.Equal(ProtocolType.Tcp, socket.ProtocolType);
            Assert.True(socket.NoDelay);
        }

        [Fact]
        public void SocketExtensions_CreateUdp_SetsDgramUdp() {
            using var socket = SocketExtensions.CreateUdp();
            Assert.Equal(SocketType.Dgram, socket.SocketType);
            Assert.Equal(ProtocolType.Udp, socket.ProtocolType);
        }

        [Fact]
        public async Task SocketExtensions_DestroyAndDestroyAsync_DisposeSafelyAndAreIdempotent() {
            var tcp = SocketExtensions.CreateTcp();
            tcp.Destroy();
            Assert.Throws<ObjectDisposedException>(() => tcp.Bind(new IPEndPoint(IPAddress.Loopback, 0)));
            tcp.Destroy();

            Socket nullSocket = null;
            nullSocket.Destroy();

            var udp = SocketExtensions.CreateUdp();
            await udp.DestroyAsync();
            Assert.Throws<ObjectDisposedException>(() => udp.Bind(new IPEndPoint(IPAddress.Loopback, 0)));
        }

        #endregion

        #region StringBuilderExtensions

        [Fact]
        public void StringBuilder_StartsWith_And_EndsWith_WorkCorrectly() {
            var sb = new StringBuilder("GET /index.html HTTP/1.1\r\n\r\n");

            Assert.True(sb.StartsWith("GET"));
            Assert.True(sb.StartsWith("GET /index.html HTTP/1.1\r\n\r\n"));
            Assert.False(sb.StartsWith("get"));
            Assert.False(sb.StartsWith("POST"));
            Assert.False(sb.StartsWith("GET /index.html HTTP/1.1\r\n\r\nEXTRA"));

            Assert.True(sb.EndsWith("\r\n\r\n"));
            Assert.True(sb.EndsWith("HTTP/1.1\r\n\r\n"));
            Assert.True(sb.EndsWith("GET /index.html HTTP/1.1\r\n\r\n"));
            Assert.False(sb.EndsWith("\r\n\n"));
            Assert.False(sb.EndsWith("GET /index.html HTTP/1.1\r\n\r\nEXTRA"));
        }

        [Fact]
        public void StringBuilder_StartsWith_And_EndsWith_ThrowOnNullOrEmpty() {
            var sb = new StringBuilder("abc");
            Assert.Throws<ArgumentNullException>(() => sb.StartsWith(null));
            Assert.Throws<ArgumentException>(() => sb.StartsWith(""));
            Assert.Throws<ArgumentNullException>(() => sb.EndsWith(null));
            Assert.Throws<ArgumentException>(() => sb.EndsWith(""));
        }

        [Fact]
        public void StringBuilder_ToStringFormat_FormatsTemplate() {
            var sb = new StringBuilder("HTTP/1.1 {0} {1}");
            Assert.Equal("HTTP/1.1 200 OK", sb.ToStringFormat(200, "OK"));
        }

        #endregion

        #region StringExtensions

        [Theory]
        [InlineData("ab", 3, "ababab")]
        [InlineData("ab", 1, "ab")]
        [InlineData("ab", 0, "ab")]
        [InlineData("ab", -2, "ab")]
        [InlineData("", 5, "")]
        public void String_Repeat_ReturnsExpectedString(string input, int count, string expected) {
            Assert.Equal(expected, input.Repeat(count));
        }

        [Fact]
        public void String_StartsWithAny_EndsWithAny_ContainsAny_WorkCorrectly() {
            const string url = "https://zorbo.example.com/chat.png";

            Assert.True(url.StartsWithAny('h', 'f'));
            Assert.False(url.StartsWithAny('H', 'x'));
            Assert.False(url.StartsWithAny(Array.Empty<char>()));

            Assert.True(url.StartsWithAny("http://", "https://"));
            Assert.False(url.StartsWithAny("ftp://", "ws://"));
            Assert.False(url.StartsWithAny(Array.Empty<string>()));

            Assert.True(url.EndsWithAny('g', 'j'));
            Assert.False(url.EndsWithAny('G', 'x'));

            Assert.True(url.EndsWithAny(".jpg", ".png"));
            Assert.False(url.EndsWithAny(".gif", ".webp"));

            Assert.True(url.ContainsAny(["foo", "zorbo", "bar"]));
            Assert.False(url.ContainsAny(["foo", "bar"]));
            Assert.False(url.ContainsAny([]));
        }

        [Fact]
        public void String_Join_NonEmptyCollection_JoinsWithDelimiter() {
            string[] items = ["alpha", "beta", "gamma"];
            Assert.Equal("alpha, beta, gamma", items.Join());
            Assert.Equal("alpha|beta|gamma", items.Join("|"));
            Assert.Equal("solo", new[] { "solo" }.Join(", "));
        }

        /// <summary>
        /// BUG: Fixed.
        /// </summary>
        [Fact]
        public void String_Join_EmptyCollection_ShouldReturnEmptyString() {
            string[] empty = [];
            string result = empty.Join(", ");
            Assert.Equal(string.Empty, result);
        }

        [Fact]
        public void String_SecureString_RoundTrips_AndHandlesNull() {
            const string secret = "S3cr3t!P@ssw0rd_🔐";
            using SecureString secure = secret.ToSecureString();

            Assert.True(secure.IsReadOnly());
            Assert.Equal(secret.Length, secure.Length);
            Assert.Equal(secret, secure.ToNativeString());

            SecureString nullSecure = null;
            Assert.Null(nullSecure.ToNativeString());
        }

        #endregion

        #region TypeExtensions

        private static class StaticSample { }
        private abstract class AbstractSample { }
        private sealed class SealedWithDefaultCtor { }
        private sealed class NoDefaultCtor { public NoDefaultCtor(int x) { _ = x; } }

        [Fact]
        public void TypeExtensions_IsStatic_And_HasDefaultConstructor_WorkCorrectly() {
            Assert.True(typeof(StaticSample).IsStatic());
            Assert.False(typeof(StaticSample).HasDefaultConstructor());

            Assert.False(typeof(AbstractSample).IsStatic());
            Assert.False(typeof(AbstractSample).HasDefaultConstructor());

            Assert.False(typeof(SealedWithDefaultCtor).IsStatic());
            Assert.True(typeof(SealedWithDefaultCtor).HasDefaultConstructor());

            Assert.False(typeof(NoDefaultCtor).IsStatic());
            Assert.False(typeof(NoDefaultCtor).HasDefaultConstructor());
        }

        #endregion
    }
}
