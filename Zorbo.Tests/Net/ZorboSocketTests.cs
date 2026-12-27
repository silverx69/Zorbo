using System.Buffers;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json.Serialization;
using Zorbo.Data;
using Zorbo.Net;
using Zorbo.Net.Messages;

namespace Zorbo.Tests.Net
{
    [Message(9999)]
    public class TestObject
    {
        public Guid GuidValue { get; set; }

        public string StringValue { get; set; }

        public NestedTestObject TestNullObject { get; set; }

        public EmptyTestObject TestEmptyObject { get; set; } = new();

        public List<NestedTestObject> NestedValues { get; set; }
    }

    public class EmptyTestObject
    {
    }

    public class NestedTestObject
    {
        public int IntValue { get; set; }

        public IPAddress IPValue { get; set; } = new([127, 0, 0, 1]);

        public List<int> ListValue { get; set; }

        public string StringValue { get; set; }

        [BinaryIgnore, JsonIgnore]
        public string IgnoredProp { get; set; } = "Ignored";
    }

    /// <summary>
    /// Shared self-signed TLS certificate fixture generated via Certificates.Generate
    /// </summary>
    public sealed class CertificateFixture : IDisposable
    {
        public string DirectoryPath { get; }
        public string PrivateFile { get; }
        public string PublicFile { get; }
        public string Password { get; set; } = "password";
        public X509Certificate2 Certificate { get; }

        public CertificateFixture() {
            DirectoryPath = Path.Combine(Path.GetTempPath(), "ZorboSocketCert_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(DirectoryPath);
            PrivateFile = Path.Combine(DirectoryPath, "server.pfx");
            PublicFile = Path.Combine(DirectoryPath, "server.pub.cer");

            Certificate = Certificates.Generate(new CertGenerationOptions {
                Name = "ZorboServer",
                LocalAddresses = Network.GetLocalAddresses(),
                Password = Password,
                PrivateFile = PrivateFile,
                PublicFile = PublicFile
            });
        }

        public X509Certificate2 LoadCopy()
            => X509CertificateLoader.LoadPkcs12FromFile(PrivateFile, Password);

        public void Dispose() {
            Certificate.Dispose();
            if (Directory.Exists(DirectoryPath))
                Directory.Delete(DirectoryPath, true);
        }
    }

    public class ZorboSocketTests(CertificateFixture certFixture) : IClassFixture<CertificateFixture>
    {
        private static readonly TimeSpan TestTimeout = TimeSpan.FromSeconds(15);

        private static TestObject CreateConsoleTestObject(bool includeAllNested = true) => new() {
            GuidValue = Guid.NewGuid(),
            StringValue = "TestString",
            NestedValues = includeAllNested
                ? [
                    new NestedTestObject {
                        IntValue = 1,
                        StringValue = "NestedTestString1",
                        ListValue = [11, 44, 902, 4232, 23232],
                        IgnoredProp = "ModifiedIgnored1"
                    },
                    new NestedTestObject {
                        IntValue = 2,
                        StringValue = "NestedTestString2",
                        ListValue = [11, 44, 902, 4232, 23232],
                        IgnoredProp = "ModifiedIgnored2"
                    },
                    new NestedTestObject {
                        IntValue = 3,
                        StringValue = "NestedTestString3",
                        ListValue = [11, 44, 902, 4232, 23232],
                        IgnoredProp = "ModifiedIgnored3"
                    }
                ]
                : [
                    new NestedTestObject {
                        IntValue = 1,
                        StringValue = "NestedTestString1",
                        ListValue = [11, 44, 902, 4232, 23232],
                        IgnoredProp = "ModifiedIgnored1"
                    }
                ]
        };

        private static void AssertTestObjectEqual(TestObject expected, object actualObj) {
            var actual = Assert.IsType<TestObject>(actualObj);
            Assert.Equal(expected.GuidValue, actual.GuidValue);
            Assert.Equal(expected.StringValue, actual.StringValue);
            Assert.Null(actual.TestNullObject);
            Assert.NotNull(actual.TestEmptyObject);
            Assert.Equal(expected.NestedValues.Count, actual.NestedValues.Count);

            for (int i = 0; i < expected.NestedValues.Count; i++) {
                Assert.Equal(expected.NestedValues[i].IntValue, actual.NestedValues[i].IntValue);
                Assert.Equal(expected.NestedValues[i].IPValue, actual.NestedValues[i].IPValue);
                Assert.Equal(expected.NestedValues[i].ListValue, actual.NestedValues[i].ListValue);
                Assert.Equal(expected.NestedValues[i].StringValue, actual.NestedValues[i].StringValue);
                Assert.Equal("Ignored", actual.NestedValues[i].IgnoredProp);
            }
        }

        private ZorboSocket StartEchoListener(bool secure = true, bool webSocketOnly = false) {
            var listener = new ZorboSocket {
                IsSecureSocket = secure,
                IsWebSocket = webSocketOnly
            };
            if (secure)
                listener.Certificate = certFixture.LoadCopy();

            listener.Accepted += (_, e) => {
                var serverClient = e.Socket;
                serverClient.Received += (s, r) => {
                    s.Send(r.Message, r.MessageType);
                    return Task.CompletedTask;
                };
                serverClient.Disconnected += async (s, _) => {
                    await s.DisposeAsync();
                };
                serverClient.BeginReceive();
                return Task.CompletedTask;
            };

            listener.Bind(new IPEndPoint(IPAddress.IPv6Any, 0));
            listener.Listen();
            listener.BeginAccept();
            return listener;
        }

        #region Console App Functional Tests (Zorbo/Program.cs)

        /// <summary>
        /// TLS and plain TCP with both single-item and multi-item NestedValues.
        /// </summary>
        [Theory]
        [InlineData(true, false)]
        [InlineData(true, true)]
        [InlineData(false, true)]
        public async Task TcpClientToZorboSocket_EchoesFramedBinaryMessage(bool secure, bool allNested) {
            await using var listener = StartEchoListener(secure: secure, webSocketOnly: false);
            var obj = CreateConsoleTestObject(allNested);

            using var tcpClient = new TcpClient();
            await tcpClient.ConnectAsync(IPAddress.IPv6Loopback, listener.LocalEndPoint.Port);

            Stream stream = tcpClient.GetStream();
            if (listener.IsSecureSocket) {
                var sslStream = new SslStream(stream, false, Certificates.SelfSignedValidationCallback);
                await sslStream.AuthenticateAsClientAsync("::1");
                stream = sslStream;
            }

            await using (stream) {
                var converter = new MessageConverter();

                using var writer = new ZBinaryWriter();
                await converter.WriteAsync(writer, obj, MessageType.Binary);

                var frame = new Frame {
                    OpCode = OpCode.Binary,
                    IsMasked = true,
                    Length = writer.Length,
                    Payload = await writer.ToArrayAsync()
                };

                writer.Clear();
                await FrameReader.WriteAsync(writer, frame);

                await stream.WriteAsync(await writer.ToArrayAsync());

                byte[] buffer = ArrayPool<byte>.Shared.Rent(8192);
                try {
                    await stream.ReadExactlyAsync(buffer.AsMemory(0, (int)frame.TotalSize - 4)).AsTask().WaitAsync(TestTimeout);

                    using var reader = new ZBinaryReader(buffer, 0, (int)frame.TotalSize - 4);
                    var echoedFrame = await FrameReader.ReadAsync(reader);
                    Assert.False(echoedFrame.Incomplete);
                    Assert.False(echoedFrame.IsMasked); // server-to-client frames are unmasked
                    Assert.Equal(OpCode.Binary, echoedFrame.OpCode);

                    reader.Clear();
                    await reader.BaseStream.WriteAsync(echoedFrame.Payload);
                    reader.Position = 0;

                    var msg = await converter.ReadAsync(reader, MessageType.Binary);
                    Assert.NotNull(msg);
                    Assert.Equal((ushort)9999, msg.Id);
                    AssertTestObjectEqual(obj, msg.Message);
                }
                finally {
                    ArrayPool<byte>.Shared.Return(buffer);
                }
            }
        }

        /// <summary>
        /// dual-mode and IsWebSocket = true listeners, over wss:// and ws://.
        /// </summary>
        [Theory]
        [InlineData(true, false)]
        [InlineData(true, true)]
        [InlineData(false, true)]
        public async Task ClientWebSocketToZorboSocket_EchoesBinaryMessage(bool secure, bool webSocketOnly) {
            await using var listener = StartEchoListener(secure: secure, webSocketOnly: webSocketOnly);
            var obj = CreateConsoleTestObject();

            using var webSocket = new ClientWebSocket();
            if (secure)
                webSocket.Options.RemoteCertificateValidationCallback = Certificates.SelfSignedValidationCallback;

            string scheme = secure ? "wss" : "ws";
            await webSocket.ConnectAsync(new Uri($"{scheme}://[::1]:{listener.LocalEndPoint.Port}"), default)
                .WaitAsync(TestTimeout);

            Assert.Equal(WebSocketState.Open, webSocket.State);

            var converter = new MessageConverter();
            using var writer = new ZBinaryWriter();
            await converter.WriteAsync(writer, obj, MessageType.Binary);

            await webSocket.SendAsync(await writer.ToArrayAsync(), WebSocketMessageType.Binary, true, default)
                .WaitAsync(TestTimeout);

            byte[] buffer = ArrayPool<byte>.Shared.Rent(8192);
            try {
                var result = await webSocket.ReceiveAsync(buffer, default).WaitAsync(TestTimeout);
                Assert.Equal(WebSocketMessageType.Binary, result.MessageType);
                Assert.True(result.EndOfMessage);

                using var messageReader = new ZBinaryReader(buffer, 0, result.Count);
                var msg = await converter.ReadAsync(messageReader, (MessageType)result.MessageType);

                Assert.NotNull(msg);
                Assert.Equal((ushort)9999, msg.Id);
                AssertTestObjectEqual(obj, msg.Message);
            }
            finally {
                ArrayPool<byte>.Shared.Return(buffer);
            }
        }

        /// <summary>
        /// repeated connect/send/receive/disconnect loop across all supported URI schemes (tcps, wss, tcp, ws).
        /// </summary>
        [Theory]
        [InlineData("tcps", true, 5)]
        [InlineData("wss", true, 5)]
        [InlineData("tcp", false, 3)]
        [InlineData("ws", false, 3)]
        public async Task ZorboSocketToZorboSocket_ConnectSendReceiveDisconnectLoop_Succeeds(
            string scheme, bool secure, int iterations) {

            await using var listener = StartEchoListener(secure: secure);
            await using var client = new ZorboSocket {
                CertificateCallback = Certificates.SelfSignedValidationCallback
            };

            var uri = new Uri($"{scheme}://[::1]:{listener.LocalEndPoint.Port}");

            for (int i = 0; i < iterations; i++) {
                var obj = CreateConsoleTestObject();
                obj.StringValue = $"Iteration-{i}";

                await client.ConnectAsync(uri).WaitAsync(TestTimeout);
                Assert.True(client.IsConnected);

                await client.SendAsync(obj).WaitAsync(TestTimeout);
                var response = await client.ReceiveAsync().WaitAsync(TestTimeout);

                Assert.NotNull(response);
                Assert.Equal((ushort)9999, response.Id);
                AssertTestObjectEqual(obj, response.Message);

                await client.DisconnectAsync().WaitAsync(TestTimeout);
                Assert.False(client.IsConnected);
            }
        }

        /// <summary>
        /// repeated connect/send/receive/disconnect reuse over ws://,
        /// plus rejection event verification on untrusted self-signed wss:// since browser-compatible
        /// ZorboWebClient leaves IZorboSocket.CertificateCallback as a no-op.
        /// </summary>
        [Fact]
        public async Task ZorboWebClientToZorboSocket_ConnectSendReceiveDisconnectLoop_Succeeds() {
            await using var listener = StartEchoListener(secure: false, webSocketOnly: true);
            await using var client = new ZorboWebClient();

            Assert.True(client.IsWebSocket);

            var uri = new Uri($"ws://[::1]:{listener.LocalEndPoint.Port}");

            for (int i = 0; i < 5; i++) {
                var obj = CreateConsoleTestObject();
                obj.StringValue = $"WebClient-{i}";

                await client.ConnectAsync(uri).WaitAsync(TestTimeout);
                Assert.True(client.IsConnected);

                await client.SendAsync(obj).WaitAsync(TestTimeout);
                var response = await client.ReceiveAsync().WaitAsync(TestTimeout);

                Assert.NotNull(response);
                Assert.Equal((ushort)9999, response.Id);
                AssertTestObjectEqual(obj, response.Message);

                await client.DisconnectAsync().WaitAsync(TestTimeout);
                Assert.False(client.IsConnected);
            }

            // Verify Rejected event fires cleanly when connecting to a self-signed TLS server
            await using var tlsListener = StartEchoListener(secure: true, webSocketOnly: true);
            var rejectedTcs = new TaskCompletionSource<Exception>(TaskCreationOptions.RunContinuationsAsynchronously);
            client.Rejected += (_, e) => {
                rejectedTcs.TrySetResult(e.Exception);
                return Task.CompletedTask;
            };
            client.Connect(new Uri($"wss://[::1]:{tlsListener.LocalEndPoint.Port}"));
            var rejectedEx = await rejectedTcs.Task.WaitAsync(TestTimeout);
            Assert.NotNull(rejectedEx);
            Assert.False(client.IsConnected);
        }

        /// <summary>
        /// event-driven workflow (connect via tcps, receive echo,
        /// temporarily unsubscribe Disconnected, DisconnectAsync, resubscribe, reconnect via wss).
        /// </summary>
        [Fact]
        public async Task ZorboSocket_EventDrivenConnectEchoAndReconnect_Succeeds() {
            await using var listener = StartEchoListener(secure: true);
            var client = new ZorboSocket {
                CertificateCallback = Certificates.SelfSignedValidationCallback
            };

            var obj = CreateConsoleTestObject();
            int receivedCount = 0;
            var secondEchoTcs = new TaskCompletionSource<ReceivedEventArgs>(TaskCreationOptions.RunContinuationsAsynchronously);
            var finalDisconnectTcs = new TaskCompletionSource<CloseStatus>(TaskCreationOptions.RunContinuationsAsynchronously);
            var failureTcs = new TaskCompletionSource<Exception>(TaskCreationOptions.RunContinuationsAsynchronously);

            async Task OnDisconnected(IZorboSocket sender, DisconnectEventArgs e) {
                await sender.DisposeAsync();
                finalDisconnectTcs.TrySetResult(e.Status);
            }

            client.Connected += (sender, _) => {
                sender.BeginReceive();
                sender.Send(obj);
                return Task.CompletedTask;
            };
            client.Rejected += (_, e) => {
                failureTcs.TrySetException(e.Exception);
                return Task.CompletedTask;
            };
            client.Exception += (_, e) => {
                failureTcs.TrySetException(e.Exception);
                return Task.CompletedTask;
            };
            client.Disconnected += OnDisconnected;
            client.Received += async (sender, e) => {
                int current = Interlocked.Increment(ref receivedCount);
                if (current == 1) {
                    AssertTestObjectEqual(obj, e.Message);
                    // Unsubscribe so socket isn't disposed on planned reconnect
                    sender.Disconnected -= OnDisconnected;
                    await sender.DisconnectAsync();
                    sender.Disconnected += OnDisconnected;

                    sender.Connect(new Uri($"wss://[::1]:{listener.LocalEndPoint.Port}"));
                }
                else if (current == 2) {
                    secondEchoTcs.TrySetResult(e);
                }
            };

            client.Connect(new Uri($"tcps://[::1]:{listener.LocalEndPoint.Port}"));

            var completed = await Task.WhenAny(secondEchoTcs.Task, failureTcs.Task).WaitAsync(TestTimeout);
            var secondEcho = await (Task<ReceivedEventArgs>)completed;
            AssertTestObjectEqual(obj, secondEcho.Message);
            Assert.True(client.IsWebSocket);

            // Trigger final disconnect and confirm resubscribed handler ran
            await client.DisconnectAsync().WaitAsync(TestTimeout);
            var status = await finalDisconnectTcs.Task.WaitAsync(TestTimeout);
            Assert.Equal(CloseStatus.NormalClosure, status);
        }

        /// <summary>
        /// Incorporates the commented TestServerSendsHTTPRequest test from Zorbo/Program.cs:
        /// when the server sends raw HTTP upgrade/accept bytes to a connected ZorboSocket client,
        /// the client detects the invalid frame opcode and disconnects cleanly without crashing.
        /// </summary>
        [Fact]
        public async Task ServerSendsRawHttpHeadersToClient_ClientDisconnectsCleanly() {
            await using var listener = new ZorboSocket {
                IsSecureSocket = true,
                Certificate = certFixture.LoadCopy()
            };

            listener.Accepted += async (_, e) => {
                var serverClient = e.Socket;
                serverClient.BeginReceive();

                await serverClient.SendAsync(
                    (Raw)HttpHelper.UpgradeWebSocketHeaderBytes(serverClient.RemoteUri, Guid.NewGuid()));
                await serverClient.SendAsync(
                    (Raw)HttpHelper.AcceptWebSocketHeaderBytes(
                        Guid.NewGuid(),
                        new("Access-Control-Allow-Origin", serverClient.RemoteUri.ToString()),
                        new("Access-Control-Allow-Credentials", "true"),
                        new("Access-Control-Allow-Headers", "content-type")));
            };

            listener.Bind(new IPEndPoint(IPAddress.IPv6Any, 0));
            listener.Listen();
            listener.BeginAccept();

            await using var client = new ZorboSocket {
                CertificateCallback = Certificates.SelfSignedValidationCallback
            };

            var disconnectTcs = new TaskCompletionSource<CloseStatus>(TaskCreationOptions.RunContinuationsAsynchronously);
            client.Disconnected += (_, e) => {
                disconnectTcs.TrySetResult(e.Status);
                return Task.CompletedTask;
            };

            await client.ConnectAsync(new Uri($"tcps://[::1]:{listener.LocalEndPoint.Port}")).WaitAsync(TestTimeout);
            client.BeginReceive();

            var closeStatus = await disconnectTcs.Task.WaitAsync(TestTimeout);
            Assert.Equal(CloseStatus.InvalidMessageType, closeStatus);
            Assert.False(client.IsConnected);
        }

        /// <summary>
        /// Incorporates TestZorboSocketUDP from Zorbo/Program.cs: clientB and clientC each send
        /// OBJ1 datagrams to clientA over IPv6 loopback and close, while clientA receives both.
        /// </summary>
        [Fact]
        public async Task ZorboSocketUDP_ReceivesDatagramsFromMultiplePeers() {
            await using var clientA = new ZorboSocket(SocketProtocol.Udp);
            await using var clientB = new ZorboSocket(SocketProtocol.Udp);
            await using var clientC = new ZorboSocket(SocketProtocol.Udp);

            var received = new List<ReceivedEventArgs>();
            var twoReceivedTcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var errorTcs = new TaskCompletionSource<Exception>(TaskCreationOptions.RunContinuationsAsynchronously);

            clientA.Bind(new IPEndPoint(IPAddress.IPv6Any, 0));
            clientA.Received += (_, e) => {
                lock (received) {
                    received.Add(e);
                    if (received.Count == 2)
                        twoReceivedTcs.TrySetResult(true);
                }
                return Task.CompletedTask;
            };
            clientA.Exception += (_, e) => {
                errorTcs.TrySetException(e.Exception);
                return Task.CompletedTask;
            };
            clientA.BeginReceive();

            clientB.Bind(new IPEndPoint(IPAddress.IPv6Any, 0));
            clientB.BeginReceive();
            int portB = clientB.LocalEndPoint.Port;

            clientC.Bind(new IPEndPoint(IPAddress.IPv6Any, 0));
            clientC.BeginReceive();
            int portC = clientC.LocalEndPoint.Port;

            var endpointA = new IPEndPoint(IPAddress.IPv6Loopback, clientA.LocalEndPoint.Port);
            var objB = CreateConsoleTestObject();
            objB.StringValue = "FromClientB";
            var objC = CreateConsoleTestObject();
            objC.StringValue = "FromClientC";

            await clientB.SendAsync(objB, endpointA).WaitAsync(TestTimeout);
            await clientB.CloseAsync();

            await clientC.SendAsync(objC, endpointA).WaitAsync(TestTimeout);
            await clientC.CloseAsync();

            var done = await Task.WhenAny(twoReceivedTcs.Task, errorTcs.Task).WaitAsync(TestTimeout);
            await done;

            Assert.Equal(2, received.Count);
            AssertTestObjectEqual(objB, received[0].Message);
            Assert.Equal(portB, ((IPEndPoint)received[0].RemoteEndPoint).Port);
            AssertTestObjectEqual(objC, received[1].Message);
            Assert.Equal(portC, ((IPEndPoint)received[1].RemoteEndPoint).Port);
        }

        #endregion

        #region Additional ZorboSocket Protocol, Fragmentation, Control, HTTP & Guard Tests

        [Fact]
        public async Task ZorboSocket_FragmentedLargeMessage_ReassemblesAcrossContinuationFrames() {
            await using var listener = StartEchoListener(secure: true);
            await using var client = new ZorboSocket {
                CertificateCallback = Certificates.SelfSignedValidationCallback,
                FragmentSize = 256 // force many continuation frames
            };

            var large = new TestObject {
                GuidValue = Guid.NewGuid(),
                StringValue = new string('Z', 5000),
                NestedValues = [
                    new NestedTestObject {
                        IntValue = 99,
                        StringValue = new string('N', 2000),
                        ListValue = [.. Enumerable.Range(1, 200)]
                    }
                ]
            };

            await client.ConnectAsync(new Uri($"wss://[::1]:{listener.LocalEndPoint.Port}")).WaitAsync(TestTimeout);
            await client.SendAsync(large).WaitAsync(TestTimeout);

            var response = await client.ReceiveAsync().WaitAsync(TestTimeout);
            Assert.NotNull(response);
            AssertTestObjectEqual(large, response.Message);
            Assert.True(client.Monitor.TotalBytesOut > 5000);
        }

        [Fact]
        public async Task ZorboSocket_PingAutomaticallyRespondsWithPong_WhenReceiveControlMessagesEnabled() {
            await using var listener = new ZorboSocket();
            listener.Accepted += (_, e) => {
                e.Socket.BeginReceive();
                return Task.CompletedTask;
            };
            listener.Bind(new IPEndPoint(IPAddress.IPv6Any, 0));
            listener.Listen();
            listener.BeginAccept();

            await using var client = new ZorboSocket {
                ReceiveControlMessages = true
            };

            await client.ConnectAsync(IPAddress.IPv6Loopback, listener.LocalEndPoint.Port).WaitAsync(TestTimeout);

            byte[] pingPayload = Encoding.UTF8.GetBytes("heartbeat-123");
            await client.SendAsync((Ping)pingPayload).WaitAsync(TestTimeout);

            var pongResult = await client.ReceiveAsync().WaitAsync(TestTimeout);
            Assert.NotNull(pongResult);
            var pong = Assert.IsType<Pong>(pongResult.Message);
            Assert.Equal(pingPayload, pong.Data);
        }

        [Fact]
        public async Task ZorboSocket_WebSocketOnlyListener_DisconnectsRawTcpClientWithPolicyViolation() {
            var serverDisconnectTcs = new TaskCompletionSource<CloseStatus>(TaskCreationOptions.RunContinuationsAsynchronously);
            await using var listener = new ZorboSocket {
                IsWebSocket = true
            };
            listener.Accepted += (_, e) => {
                e.Socket.Disconnected += (_, dc) => {
                    serverDisconnectTcs.TrySetResult(dc.Status);
                    return Task.CompletedTask;
                };
                e.Socket.BeginReceive();
                return Task.CompletedTask;
            };
            listener.Bind(new IPEndPoint(IPAddress.IPv6Any, 0));
            listener.Listen();
            listener.BeginAccept();

            await using var rawClient = new ZorboSocket();
            await rawClient.ConnectAsync(new Uri($"tcp://[::1]:{listener.LocalEndPoint.Port}")).WaitAsync(TestTimeout);
            await rawClient.SendAsync(CreateConsoleTestObject()).WaitAsync(TestTimeout);

            var status = await serverDisconnectTcs.Task.WaitAsync(TestTimeout);
            Assert.Equal(CloseStatus.PolicyViolation, status);
        }

        [Fact]
        public async Task ZorboSocket_UnmaskedClientFrame_DisconnectedWithProtocolError() {
            var serverDisconnectTcs = new TaskCompletionSource<CloseStatus>(TaskCreationOptions.RunContinuationsAsynchronously);
            await using var listener = new ZorboSocket();
            listener.Accepted += (_, e) => {
                e.Socket.Disconnected += (_, dc) => {
                    serverDisconnectTcs.TrySetResult(dc.Status);
                    return Task.CompletedTask;
                };
                e.Socket.BeginReceive();
                return Task.CompletedTask;
            };
            listener.Bind(new IPEndPoint(IPAddress.IPv6Any, 0));
            listener.Listen();
            listener.BeginAccept();

            using var tcp = new TcpClient();
            await tcp.ConnectAsync(IPAddress.IPv6Loopback, listener.LocalEndPoint.Port);
            byte[] unmaskedFrame = await FrameReader.WriteAsync(new Frame(OpCode.Binary, 3, [1, 2, 3], masked: false));
            await tcp.GetStream().WriteAsync(unmaskedFrame);

            var status = await serverDisconnectTcs.Task.WaitAsync(TestTimeout);
            Assert.Equal(CloseStatus.ProtocolError, status);
        }

        [Fact]
        public async Task ZorboSocket_HttpRequestEvent_HandlesPostBodyAndRepliesToHttpClient() {
            var requestTcs = new TaskCompletionSource<(string Method, string Resource, string Body)>(
                TaskCreationOptions.RunContinuationsAsynchronously);

            await using var listener = new ZorboSocket();
            listener.Accepted += (_, e) => {
                e.Socket.HttpRequest += async (s, req) => {
                    req.Content.Position = 0;
                    string body = Encoding.UTF8.GetString(await req.Content.ToArrayAsync());
                    requestTcs.TrySetResult((req.Method, req.Resource, body));

                    byte[] replyBody = Encoding.UTF8.GetBytes("pong-http");
                    await s.SendAsync((Raw)HttpHelper.ResponseHeaderBytes(
                        HttpStatusCode.OK,
                        extra_headers: [
                            new("Content-Type", "text/plain"),
                            new("Content-Length", replyBody.Length.ToString())
                        ]));
                    await s.SendAsync((Raw)replyBody);
                    s.Disconnect();
                };
                e.Socket.BeginReceive();
                return Task.CompletedTask;
            };
            listener.Bind(new IPEndPoint(IPAddress.IPv6Any, 0));
            listener.Listen();
            listener.BeginAccept();

            using var http = new HttpClient();
            using var content = new StringContent("hello-server", Encoding.UTF8, "text/plain");
            using var response = await http.PostAsync(
                $"http://[::1]:{listener.LocalEndPoint.Port}/test/echo", content).WaitAsync(TestTimeout);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal("pong-http", await response.Content.ReadAsStringAsync());

            var (Method, Resource, Body) = await requestTcs.Task.WaitAsync(TestTimeout);
            Assert.Equal("POST", Method);
            Assert.Equal("test/echo", Resource);
            Assert.Equal("hello-server", Body);
        }

        [Fact]
        public async Task ZorboSocket_AcceptAsync_AcceptsDirectConnection() {
            await using var listener = new ZorboSocket();
            listener.Bind(new IPEndPoint(IPAddress.Loopback, 0));
            listener.Listen();
            Assert.True(listener.IsListening);

            var acceptTask = listener.AcceptAsync();

            await using var client = new ZorboSocket();
            await client.ConnectAsync("127.0.0.1", listener.LocalEndPoint.Port).WaitAsync(TestTimeout);

            await using var accepted = await acceptTask.WaitAsync(TestTimeout);
            Assert.True(accepted.IsConnected);
            Assert.Equal(client.LocalEndPoint.Port, accepted.RemoteEndPoint.Port);
        }

        [Fact]
        public async Task ZorboSocket_And_ZorboWebClient_GuardClauses_ThrowExpectedExceptions() {
            await using var tcp = new ZorboSocket();
            Assert.Throws<ArgumentNullException>(() => new ZorboSocket(SocketProtocol.Tcp, null));
            Assert.Throws<ArgumentNullException>(() => tcp.Connect((Uri)null));
            await Assert.ThrowsAsync<ArgumentNullException>(async () => await tcp.ConnectAsync((Uri)null));
            Assert.Throws<InvalidOperationException>(() => tcp.Connect(new Uri("http://localhost:1234")));
            await Assert.ThrowsAsync<InvalidOperationException>(async () => await tcp.ConnectAsync(new Uri("ftp://localhost:1234")));

            tcp.Bind(new IPEndPoint(IPAddress.Loopback, 0));
            tcp.Listen();
            Assert.Throws<InvalidOperationException>(() => tcp.Listen());

            await using var udp = new ZorboSocket(SocketProtocol.Udp);
            Assert.Throws<InvalidOperationException>(() => udp.Connect(IPAddress.Loopback, 1234));
            await Assert.ThrowsAsync<InvalidOperationException>(async () => await udp.ConnectAsync(IPAddress.Loopback, 1234));
            Assert.Throws<InvalidOperationException>(() => udp.Send(CreateConsoleTestObject()));
            await Assert.ThrowsAsync<InvalidOperationException>(async () => await udp.SendAsync(CreateConsoleTestObject()));

            await using var web = new ZorboWebClient();
            Assert.Throws<InvalidOperationException>(() => web.Connect(new Uri("tcps://localhost:1234")));
            await Assert.ThrowsAsync<InvalidOperationException>(async () => await web.ConnectAsync(new Uri("https://localhost:1234")));
            IZorboSocket asInterface = web;
            Assert.Throws<PlatformNotSupportedException>(() => asInterface.Accepted += (_, _) => Task.CompletedTask);
            Assert.Throws<PlatformNotSupportedException>(() => asInterface.HttpRequest += (_, _) => Task.CompletedTask);
        }


        /// <summary>
        /// BUG: Fixed.
        /// </summary>
        [Fact]
        public async Task ZorboSocket_TcpReceive_ShouldRecordInboundBytesInMonitor() {
            await using var listener = StartEchoListener(secure: false);
            await using var client = new ZorboSocket();

            await client.ConnectAsync(new Uri($"tcp://[::1]:{listener.LocalEndPoint.Port}")).WaitAsync(TestTimeout);
            await client.SendAsync(CreateConsoleTestObject()).WaitAsync(TestTimeout);

            var response = await client.ReceiveAsync().WaitAsync(TestTimeout);
            Assert.NotNull(response);
            Assert.True(client.Monitor.TotalBytesOut > 0);
            Assert.True(client.Monitor.TotalBytesIn > 0);
        }

        /// <summary>
        /// BUG: Fixed
        /// </summary>
        [Fact]
        public async Task ZorboSocket_FragmentationWithNonPowerOfTwoFragmentSize_ShouldPreserveAllBytes() {
            await using var listener = StartEchoListener(secure: false);
            await using var client = new ZorboSocket {
                FragmentSize = 300 // ArrayPool rents 512 bytes (> 300)
            };

            var large = new TestObject {
                GuidValue = Guid.NewGuid(),
                StringValue = new string('A', 2000),
                NestedValues = []
            };

            await client.ConnectAsync(new Uri($"tcp://[::1]:{listener.LocalEndPoint.Port}")).WaitAsync(TestTimeout);
            await client.SendAsync(large).WaitAsync(TestTimeout);

            var response = await client.ReceiveAsync().WaitAsync(TestTimeout);
            Assert.NotNull(response);
            AssertTestObjectEqual(large, response.Message);
        }


        [Fact]
        public async Task ZorboSocket_ConcurrentQueuedSends_DeliverAllMessagesInOrder() {
            const int totalMessages = 15;
            var allReceived = new TaskCompletionSource<List<string>>(TaskCreationOptions.RunContinuationsAsynchronously);
            var receivedOrder = new List<string>();

            await using var listener = StartEchoListener(secure: true);
            await using var client = new ZorboSocket {
                CertificateCallback = Certificates.SelfSignedValidationCallback
            };

            client.Received += (_, e) => {
                var msg = e.MessageAs<TestObject>();
                lock (receivedOrder) {
                    receivedOrder.Add(msg.StringValue);
                    if (receivedOrder.Count == totalMessages)
                        allReceived.TrySetResult([.. receivedOrder]);
                }
                return Task.CompletedTask;
            };

            await client.ConnectAsync(new Uri($"tcps://[::1]:{listener.LocalEndPoint.Port}")).WaitAsync(TestTimeout);
            client.BeginReceive();

            var expected = Enumerable.Range(0, totalMessages).Select(i => $"Queued-{i}").ToList();
            foreach (string label in expected) {
                client.Send(new TestObject {
                    GuidValue = Guid.NewGuid(),
                    StringValue = label,
                    NestedValues = []
                });
            }

            var actual = await allReceived.Task.WaitAsync(TestTimeout);
            Assert.Equal(expected, actual);
        }

        [Fact]
        public async Task ZorboWebClient_EventDrivenMode__BehavesCorrectly() {
            await using var listener = StartEchoListener(secure: false, webSocketOnly: true);
            await using var client = new ZorboWebClient();

            var echoTcs = new TaskCompletionSource<TestObject>(TaskCreationOptions.RunContinuationsAsynchronously);
            var disconnectTcs = new TaskCompletionSource<CloseStatus>(TaskCreationOptions.RunContinuationsAsynchronously);
            
            var sent = CreateConsoleTestObject();

            client.Connected += (s, _) => {
                s.BeginReceive();
                s.Send(sent);
                return Task.CompletedTask;
            };
            client.Received += (_, e) => {
                echoTcs.TrySetResult(e.MessageAs<TestObject>());
                return Task.CompletedTask;
            };
            client.Disconnected += (_, e) => {
                disconnectTcs.TrySetResult(e.Status);
                return Task.CompletedTask;
            };

            client.Connect(IPAddress.IPv6Loopback, listener.LocalEndPoint.Port);

            var echoed = await echoTcs.Task.WaitAsync(TestTimeout);
            AssertTestObjectEqual(sent, echoed);

            // Calling BeginReceive() again while receive loop is active throws InvalidOperationException
            Assert.Throws<InvalidOperationException>(() => client.BeginReceive());

            await client.DisconnectAsync().WaitAsync(TestTimeout);
            Assert.Equal(CloseStatus.NormalClosure, await disconnectTcs.Task.WaitAsync(TestTimeout));
        }

        [Fact]
        public async Task ZorboSocket_ProcessHttpRequestsDisabled_AndMaxMessageSizeExceeded_DisconnectWithExpectedStatus() {
            // 1. ProcessHTTPRequests = false -> CloseStatus.InvalidPayloadData
            var httpDcTcs = new TaskCompletionSource<CloseStatus>(TaskCreationOptions.RunContinuationsAsynchronously);
            await using var noHttpListener = new ZorboSocket();
            noHttpListener.AllowHTTPRequests = false;
            noHttpListener.Accepted += (_, e) => {
                var srv = (ZorboSocket)e.Socket;
                srv.Disconnected += (_, dc) => {
                    httpDcTcs.TrySetResult(dc.Status);
                    return Task.CompletedTask;
                };
                srv.BeginReceive();
                return Task.CompletedTask;
            };
            noHttpListener.Bind(new IPEndPoint(IPAddress.IPv6Any, 0));
            noHttpListener.Listen();
            noHttpListener.BeginAccept();

            using (var tcp = new TcpClient()) {
                await tcp.ConnectAsync(IPAddress.IPv6Loopback, noHttpListener.LocalEndPoint.Port);
                byte[] getBytes = Encoding.UTF8.GetBytes("GET /index.html HTTP/1.1\r\nHost: localhost\r\n\r\n");
                await tcp.GetStream().WriteAsync(getBytes);
                Assert.Equal(CloseStatus.InvalidPayloadData, await httpDcTcs.Task.WaitAsync(TestTimeout));
            }

            // 2. Payload exceeding MaxMessageSize -> CloseStatus.MessageTooBig
            var tooBigTcs = new TaskCompletionSource<CloseStatus>(TaskCreationOptions.RunContinuationsAsynchronously);
            await using var smallMaxListener = new ZorboSocket();
            smallMaxListener.MaxMessageSize = 128;
            smallMaxListener.Accepted += (_, e) => {
                e.Socket.Disconnected += (_, dc) => {
                    tooBigTcs.TrySetResult(dc.Status);
                    return Task.CompletedTask;
                };
                e.Socket.BeginReceive();
                return Task.CompletedTask;
            };
            smallMaxListener.Bind(new IPEndPoint(IPAddress.IPv6Any, 0));
            smallMaxListener.Listen();
            smallMaxListener.BeginAccept();

            await using var client = new ZorboSocket();
            await client.ConnectAsync(IPAddress.IPv6Loopback, smallMaxListener.LocalEndPoint.Port).WaitAsync(TestTimeout);
            await client.SendAsync(new TestObject {
                GuidValue = Guid.NewGuid(),
                StringValue = new string('X', 256),
                NestedValues = []
            }).WaitAsync(TestTimeout);

            Assert.Equal(CloseStatus.MessageTooBig, await tooBigTcs.Task.WaitAsync(TestTimeout));
        }

        #endregion
    }
}
