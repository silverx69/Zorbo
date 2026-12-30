using System.Net;
using System.Text;
using Zorbo.Net;

namespace Zorbo.Tests.Net
{
    public class HttpHelperAndNetworkTests
    {
        [Fact]
        public void GetAcceptKeyHash_MatchesRfc6455TestVector_AndSupportsGuidOverload() {
            // RFC 6455 Section 1.3 standard example
            const string clientKey = "dGhlIHNhbXBsZSBub25jZQ==";
            const string expectedAccept = "s3pPLMBiTxaQ9kYGzzhZRbK+xOo=";

            Assert.Equal(expectedAccept, HttpHelper.GetAcceptKeyHash(clientKey));

            Guid guid = Guid.NewGuid();
            string fromGuid = HttpHelper.GetAcceptKeyHash(guid);
            string fromBase64 = HttpHelper.GetAcceptKeyHash(Convert.ToBase64String(guid.ToByteArray()));
            Assert.Equal(fromBase64, fromGuid);
        }

        [Fact]
        public void ParseRequestHeaders_ExtractsMethodResourceProtocolAndUppercasedHeaders() {
            string raw =
                "get /uploads/ss.png?v=1 HTTP/1.1\r\n" +
                "Host: localhost:9999\r\n" +
                "Content-Type: image/png\r\n" +
                "Content-Length: 42\r\n\r\n";

            var req = HttpHelper.ParseRequestHeaders(raw);

            Assert.Equal("GET", req.Method);
            Assert.Equal("uploads/ss.png?v=1", req.Resource);
            Assert.Equal("HTTP/1.1", req.Protocol);
            Assert.Equal("localhost:9999", req.Headers["HOST"]);
            Assert.Equal("image/png", req.Headers["CONTENT-TYPE"]);
            Assert.Equal("42", req.Headers["CONTENT-LENGTH"]);

            // Non-matching request line returns empty metadata
            var invalid = HttpHelper.ParseRequestHeaders("NOT_AN_HTTP_HEADER");
            Assert.Null(invalid.Method);
            Assert.Empty(invalid.Headers);
        }

        [Fact]
        public void ResponseHeader_And_ParseResponseHeaders_RoundTrip() {
            byte[] bytes = HttpHelper.ResponseHeaderBytes(
                HttpStatusCode.OK,
                new KeyValuePair<string, string>("Server", "ZorboTest"),
                new KeyValuePair<string, string>("Content-Type", "image/png"),
                new KeyValuePair<string, string>("Content-Length", "128"));

            string headerText = Encoding.UTF8.GetString(bytes);
            Assert.StartsWith("HTTP/1.1 200 OK\r\n", headerText);
            Assert.EndsWith("\r\n\r\n", headerText);

            var parsed = HttpHelper.ParseResponseHeaders(headerText);
            Assert.Equal("HTTP/1.1", parsed.Protocol);
            Assert.Equal(HttpStatusCode.OK, parsed.Code);
            Assert.Equal("ZorboTest", parsed.Headers["SERVER"]);
            Assert.Equal("*", parsed.Headers["ACCESS-CONTROL-ALLOW-ORIGIN"]);
            Assert.Equal("keep-alive", parsed.Headers["CONNECTION"]);
            Assert.Equal("image/png", parsed.Headers["CONTENT-TYPE"]);
            Assert.Equal("128", parsed.Headers["CONTENT-LENGTH"]);
        }

        [Fact]
        public void WebSocketUpgradeAndAcceptHeaders_AllOverloads_ProduceValidHandshake() {
            Guid session = Guid.NewGuid();
            string expectedKey = Convert.ToBase64String(session.ToByteArray());
            var uri = new Uri("wss://[::1]:9999/chat?room=general");

            // Upgrade overloads
            byte[] upFromUriGuid = HttpHelper.UpgradeWebSocketHeaderBytes(
                uri, session, new KeyValuePair<string, string>("Origin", "https://zorbo.local"));
            var parsedReq = HttpHelper.ParseRequestHeaders(Encoding.UTF8.GetString(upFromUriGuid));

            Assert.Equal("GET", parsedReq.Method);
            Assert.Equal("chat?room=general", parsedReq.Resource);
            Assert.Equal("HTTP/1.1", parsedReq.Protocol);
            Assert.Equal("[::1]", parsedReq.Headers["HOST"]);
            Assert.Equal("Upgrade", parsedReq.Headers["CONNECTION"]);
            Assert.Equal("websocket", parsedReq.Headers["UPGRADE"]);
            Assert.Equal("13", parsedReq.Headers["SEC-WEBSOCKET-VERSION"]);
            Assert.Equal(expectedKey, parsedReq.Headers["SEC-WEBSOCKET-KEY"]);
            Assert.Equal("https://zorbo.local", parsedReq.Headers["ORIGIN"]);

            byte[] upHostGuid = HttpHelper.UpgradeWebSocketHeaderBytes("example.com", session);
            byte[] upHostKey = HttpHelper.UpgradeWebSocketHeaderBytes("example.com", expectedKey);
            Assert.Equal(upHostKey, upHostGuid);

            // Accept overloads
            byte[] acceptGuid = HttpHelper.AcceptWebSocketHeaderBytes(
                session, new KeyValuePair<string, string>("Access-Control-Allow-Credentials", "true"));
            byte[] acceptKey = HttpHelper.AcceptWebSocketHeaderBytes(
                expectedKey, new KeyValuePair<string, string>("Access-Control-Allow-Credentials", "true"));
            Assert.Equal(acceptKey, acceptGuid);

            var parsedResp = HttpHelper.ParseResponseHeaders(Encoding.UTF8.GetString(acceptGuid));
            Assert.Equal("HTTP/1.1", parsedResp.Protocol);
            Assert.Equal(HttpStatusCode.SwitchingProtocols, parsedResp.Code);
            Assert.Equal("websocket", parsedResp.Headers["UPGRADE"]);
            Assert.Equal("Upgrade", parsedResp.Headers["CONNECTION"]);
            Assert.Equal(HttpHelper.GetAcceptKeyHash(session), parsedResp.Headers["SEC-WEBSOCKET-ACCEPT"]);
            Assert.Equal("true", parsedResp.Headers["ACCESS-CONTROL-ALLOW-CREDENTIALS"]);
        }

        [Fact]
        public async Task Network_GetLocalAddresses_AndAsync_ReturnNonNullList() {
            var syncAddresses = Network.GetLocalAddresses();
            var asyncAddresses = await Network.GetLocalAddressesAsync();

            Assert.NotNull(syncAddresses);
            Assert.NotNull(asyncAddresses);
            Assert.NotEmpty(syncAddresses);
            Assert.Equal(syncAddresses, asyncAddresses);
        }
    }
}
