using System.Buffers;
using System.Diagnostics;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json.Serialization;
using Zorbo.Chat;
using Zorbo.Chat.Messages;
using Zorbo.Chat.Server;
using Zorbo.Collections;
using Zorbo.Data;
using Zorbo.Net;
using Zorbo.Net.Messages;

namespace Zorbo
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

    internal class Program
    {
        static ChatServer server;
        static ZorboSocket listener;

        static readonly ObservableList<ClientProfile> chatClientUsers = [];

        // create somewhat complex custom object
        static readonly TestObject OBJ1 = new() {
            GuidValue = Guid.NewGuid(),
            StringValue = "TestString",
            NestedValues = [
                new NestedTestObject() {
                    IntValue = 1,
                    StringValue = "NestedTestString1",
                    ListValue = [11, 44, 902, 4232, 23232]
                },
                /*
                new NestedTestObject() {
                    IntValue = 2,
                    StringValue = "NestedTestString2",
                    ListValue = [11, 44, 902, 4232, 23232]
                },
                new NestedTestObject() {
                    IntValue = 3,
                    StringValue = "NestedTestString3",
                    ListValue = [11, 44, 902, 4232, 23232]
                }
                */
            ]
        };

        static void Main(string[] args) => Run().Wait();

        static async Task Run() {
            await TestZorboSocketListener();
            //await TestZorboChatServer();
            await TestZorboSocketUDP();
            Console.Read();
        }

        static X509Certificate2 GenerateCertificate(string password) {
            string appDir = AppDomain.CurrentDomain.BaseDirectory;
            string privateKey = Path.Combine(appDir, "server.pfx");
            if (!File.Exists(privateKey)) {
                return Certificates.Generate(new CertGenerationOptions() {
                    Name = "ZorboServer",
                    //Address = Network.GetLocalAddresses(),
                    LocalAddresses = Network.GetLocalAddresses(),
                    Password = password,
                    PrivateFile = privateKey,
                    PublicFile = Path.Combine(appDir, "server.pub.cer")
                });
            }
            return X509CertificateLoader.LoadPkcs12FromFile(privateKey, password);
        }

        static async Task TestZorboChatServer() {
            server = new ChatServer();
            await server.StartAsync();

            Console.WriteLine("Chat server is running.");

            Console.WriteLine("Testing Http Requests...");
            await TestZorboChatServerHttp();

            Console.WriteLine("Chat client connecting...");

            //var client = new ZorboSocket();
            var client = new Chat.Client.ChatClient();

            client.Connected += ChatClient_Connected;
            client.Rejected += ChatClient_Rejected;
            client.Received += ChatClient_Received;
            client.Exception += ChatClient_Exception;
            client.Disconnected += ChatClient_Disconnected;
            client.CertificateCallback = Certificates.SelfSignedValidationCallback;

            client.Connect(IPAddress.IPv6Loopback, server.LocalEndPoint.Port);
        }

        static async Task TestZorboChatServerHttp() {
            using var testHandler = new HttpClientHandler() {
                ServerCertificateCustomValidationCallback = Certificates.SelfSignedValidationCallback
            };
            //using var testClient = new HttpClient();
            using var testClient = new HttpClient(testHandler);
            try {
                using var response = await testClient.GetAsync(new Uri($"https://[::1]:{server.LocalEndPoint.Port}/ss.png"));

                if (response.IsSuccessStatusCode) {
                    Console.WriteLine("GET Response: {0}", response.Content.Headers.ContentType);
                    Console.WriteLine("    Response Length: {0}", response.Content.Headers.ContentLength);

                    using var stream = await response.Content.ReadAsStreamAsync();
                    Console.WriteLine("    Stream Length: {0}", stream.Length);
                }
                else
                    Console.WriteLine("GET Error: {0}", response.StatusCode);
            }
            catch (Exception ex) {
                Console.WriteLine(ex.Message);
            }
        }

        #region " ChatClient Handlers "

        private static Task ChatClient_Connected(Chat.Client.ChatClient sender, EventArgs e) {
            Console.WriteLine("Chat client connected.");

            sender.Send(new ClientProfile() {
                Guid = Guid.NewGuid(),
                Username = "ZorboUser",
                Age = 99,
                Country = Country.Canada,
                Region = "Awkward",
                Status = "I really like using Zorbo!",
                Flags = SupportFlags.ALL
            });

            return Task.CompletedTask;
        }

        private static Task ChatClient_Rejected(Chat.Client.ChatClient sender, RejectedEventArgs e) {
            Console.WriteLine("Chat client rejected.");
            return Task.CompletedTask;
        }

        private static Task ChatClient_Received(Chat.Client.ChatClient sender, ClientReceivedEventArgs e) {
            switch (e.MessageId) {
                case MessageId.SERVER_LOGIN_ACK:
                    return ChatClient_Login(sender, e.MessageAs<ServerLoginAck>());
                case MessageId.SERVER_PROFILE:
                    return ChatClient_ServerInfo(e.MessageAs<ServerProfile>());
                case MessageId.SERVER_USERLIST:
                    return ChatClient_Userlist(e.MessageAs<ServerUserlist>());
                case MessageId.SERVER_JOINED:
                    return ChatClient_Joined(e.MessageAs<ServerJoined>());
                case MessageId.SERVER_PARTED:
                    return ChatClient_Parted(e.MessageAs<ServerParted>());
                case MessageId.SERVER_PUBLIC:
                    return ChatClient_Public(e.MessageAs<ServerPublic>());
                case MessageId.SERVER_PRIVATE:
                    return ChatClient_Private(e.MessageAs<ServerPrivate>());
            }
            return Task.CompletedTask;
        }

        private static Task ChatClient_Login(Chat.Client.ChatClient sender, ServerLoginAck e) {
            chatClientUsers.Clear();
            chatClientUsers.Add(new(e));

            Console.WriteLine("Chat client logged in.");
            Console.WriteLine("Chat client profile: {0}", JsonSerializer.Serialize(e));

            sender.Send(new ClientPublic("Hello everyone!"));
            sender.Send(new ClientPrivate(e.Guid, "Hello to myself!"));

            return Task.CompletedTask;
        }

        private static Task ChatClient_ServerInfo(ServerProfile e) {
            Console.WriteLine("Server: {0}", e.Name);
            Console.WriteLine("Version: {0}", e.Version);
            Console.WriteLine("Topic: {0}", e.Topic);
            return Task.CompletedTask;
        }

        private static Task ChatClient_Userlist(ServerUserlist e) {
            chatClientUsers.AddRange(e.Users);
            Console.WriteLine("Chat client users: {0}", chatClientUsers.Count);
            return Task.CompletedTask;
        }

        private static Task ChatClient_Joined(ServerJoined e) {
            var user = chatClientUsers.Find(s => s.Guid.Equals(e.Guid));
            if (user is not null)
                user.CopyFrom(e);
            else
                chatClientUsers.Add(user = new(e));

            Console.WriteLine("{0} joined the chat.", user.Username);
            return Task.CompletedTask;
        }

        private static Task ChatClient_Parted(ServerParted e) {
            var user = chatClientUsers.Find(s => s.Guid.Equals(e.Guid));
            if (user is null) return Task.CompletedTask;

            chatClientUsers.Remove(user);

            Console.WriteLine("{0} has left the chat.", user.Username);
            return Task.CompletedTask;
        }

        private static Task ChatClient_Public(ServerPublic e) {
            var user = chatClientUsers.Find(s => s.Guid.Equals(e.Sender));
            if (user is null) return Task.CompletedTask;

            Console.WriteLine("{0}> {1}", user.Username, e.Message);
            return Task.CompletedTask;
        }

        private static Task ChatClient_Private(ServerPrivate e) {
            var user = chatClientUsers.Find(s => s.Guid.Equals(e.Sender));
            if (user is null) return Task.CompletedTask;

            Console.WriteLine("{0} (PM)> {1}", user.Username, e.Message);
            return Task.CompletedTask;
        }

        private static Task ChatClient_Exception(Chat.Client.ChatClient sender, ExceptionEventArgs e) {
            Console.WriteLine("Chat client threw exception: {0}", e.Exception.Message);
            return Task.CompletedTask;
        }

        private static async Task ChatClient_Disconnected(Chat.Client.ChatClient sender, DisconnectEventArgs e) {
            Console.WriteLine("Chat client disconnected.");
            await sender.DisposeAsync();
        }

        #endregion

        static async Task TestZorboSocketListener() {
            // start listener as ZorboSocket
            listener = new ZorboSocket();

            // communicate using TLS
            listener.IsSecureSocket = true;
            listener.Certificate = GenerateCertificate("password");

            // communicate with websockets only
            //listener.IsWebSocket = true;
            listener.Accepted += Listener_Accepted;
            listener.Rejected += Listener_Rejected;
            listener.Exception += Listener_Exception;

            listener.Bind(new IPEndPoint(IPAddress.IPv6Any, 0));
            listener.Listen();
            listener.BeginAccept();
            
            TestTcpClientToZorboSocket();
            TestWebSocketToZorboSocket();
            TestZorboSocketToZorboSocket();
        }

        static async void TestTcpClientToZorboSocket() {
            // start client as TcpClient
            using var tcpClient = new TcpClient();

            await tcpClient.ConnectAsync(IPAddress.IPv6Loopback, listener.LocalEndPoint.Port);

            Console.WriteLine("TcpClient connected successfully.");

            Stream stream = tcpClient.GetStream();

            if (listener.IsSecureSocket) {
                //var sslStream = new SslStream(stream, false);
                // accept self-signed certificates
                var sslStream = new SslStream(stream, false, Certificates.SelfSignedValidationCallback);

                sslStream.AuthenticateAsClient("::1");

                stream = sslStream;
            }

            var converter = new MessageConverter();

            // get serialized data
            using var writer = new ZBinaryWriter();
            await converter.WriteAsync(writer, OBJ1, MessageType.Binary);

            // write data as a websocket frame
            var frame = new Frame() {
                OpCode = OpCode.Binary,
                IsMasked = true,
                Length = writer.Length,
                Payload = await writer.ToArrayAsync()
            };

            writer.Clear();
            await FrameReader.WriteAsync(writer, frame);

            // send from TcpClient to ZorboSocket
            await stream.WriteAsync(await writer.ToArrayAsync());

            // read echo from ZorboSocket
            byte[] buffer = ArrayPool<byte>.Shared.Rent(8192);

            // frame totalSize - maskLen
            int expectedSize = (int)frame.TotalSize - 4;

            await stream.ReadExactlyAsync(buffer.AsMemory(0, expectedSize));

            // read frame data
            using var reader = new ZBinaryReader(buffer, 0, expectedSize);
            frame = await FrameReader.ReadAsync(reader);

            // load payload into binary reader
            reader.Clear();
            await reader.BaseStream.WriteAsync(frame.Payload);
            reader.Position = 0;

            // read payload data
            var msg = await converter.ReadAsync(reader, MessageType.Binary);

            Console.WriteLine("TcpClient received message.");
            Console.WriteLine(JsonSerializer.Serialize(msg.Message));

            ArrayPool<byte>.Shared.Return(buffer);

            await stream.DisposeAsync();
        }

        static async void TestWebSocketToZorboSocket() {
            // start client as .net websocket
            using var webSocket = new ClientWebSocket();

            // accept self-signed certificates
            webSocket.Options.RemoteCertificateValidationCallback = Certificates.SelfSignedValidationCallback;

            await webSocket.ConnectAsync(new($"wss://[::1]:{listener.LocalEndPoint.Port}"), default);

            Console.WriteLine("WebSocket connected successfully.");

            var converter = new MessageConverter();

            using var writer = new ZBinaryWriter();
            await converter.WriteAsync(writer, OBJ1, MessageType.Binary);

            // send from .net websocket to ZorboSocket
            await webSocket.SendAsync(await writer.ToArrayAsync(), WebSocketMessageType.Binary, true, default);

            // read echo from ZorboSocket
            byte[] buffer = ArrayPool<byte>.Shared.Rent(8192);
            var result = await webSocket.ReceiveAsync(buffer, default);

            // websockets already communicate in frames
            // read payload data
            using var messageReader = new ZBinaryReader(buffer, 0, result.Count);
            var msg = await converter.ReadAsync(messageReader, (MessageType)result.MessageType);

            // print
            Console.WriteLine("WebSocket received message.\r\n{0}", JsonSerializer.Serialize(msg.Message));

            ArrayPool<byte>.Shared.Return(buffer);
        }

        static async void TestZorboSocketToZorboSocket() {

            // start client as zorbosocket
            var client = new ZorboSocket();
            
            // start client as clientwebsocket (browser compatible)
            //var client = new ZorboWebClient();

            //client.Connected += Client_Connected;
            //client.Rejected += Client_Rejected;
            //client.Received += Client_Received;
            client.Exception += Client_Exception;
            //client.Disconnected += Client_Disconnected;

            // accept self-signed certificates
            client.CertificateCallback = Certificates.SelfSignedValidationCallback;
            
            int count = -1;
            while (++count < 20) {
                // connect as a websocket
                await client.ConnectAsync(new Uri($"tcps://[::1]:{listener.LocalEndPoint.Port}"));

                Console.WriteLine("ZorboSocket connected.");

                await client.SendAsync(OBJ1);

                var response = client.ReceiveAsync();
                var response2 = client.ReceiveAsync();

                Debug.Assert(response != response2);

                //Console.WriteLine("ZorboSocket received message.\r\n{0}", JsonSerializer.Serialize(response.Message));

                //await Task.Delay(1000);
                Task.WaitAny(response, response2);
                //Task.WaitAll(response, response2);

                await client.DisconnectAsync();

                var result = await response;
                Console.WriteLine(result == null ? "Receive interrupted." : "Receive completed.");

                var result2 = await response2;
                Console.WriteLine(result2 == null ? "Receive2 interrupted." : "Receive2 completed.");

                Console.WriteLine("ZorboSocket disconnected.");

                await Task.Delay(1000);
            }

            await client.DisposeAsync();
        }

        #region " Listener Event Handlers "

        static async Task Listener_Accepted(IZorboSocket sender, AcceptEventArgs e) {
            Console.WriteLine("Server accepted successfully.");

            var serverClient = e.Socket;
            serverClient.Received += Listener_Received;
            serverClient.Exception += Listener_Exception;
            serverClient.Disconnected += Listener_Disconnected;
            serverClient.BeginReceive();

            //await TestServerSendsHTTPRequest(serverClient);
        }

        // This is an error? and a peculiar capability, this tests what happens to the client when it occurs.
        static async Task TestServerSendsHTTPRequest(IZorboSocket serverClient) {
            await serverClient.SendAsync((Raw)HttpHelper.UpgradeWebSocketHeaderBytes(serverClient.RemoteUri, Guid.NewGuid()));

            await serverClient.SendAsync((Raw)HttpHelper.AcceptWebSocketHeaderBytes(
                Guid.NewGuid(), 
                new("Access-Control-Allow-Origin", serverClient.RemoteUri.ToString()),
                new("Access-Control-Allow-Credentials", "true"),
                new("Access-Control-Allow-Headers", "content-type")));
        }

        static Task Listener_Rejected(IZorboSocket sender, RejectedEventArgs e) {
            Console.WriteLine("Server rejected connection. Reason: {0}", e.Exception.Message);
            return Task.CompletedTask;
        }

        static Task Listener_Exception(IZorboSocket sender, ExceptionEventArgs e) {
            Console.WriteLine("Server client threw exception: {0}", e.Exception.Message);
            return Task.CompletedTask;
        }

        static int dc_count = 0;
        static async Task Listener_Disconnected(IZorboSocket sender, DisconnectEventArgs e) {
            Console.WriteLine($"Server disconnect detected. ({++dc_count})");
            await sender.DisposeAsync();
        }

        static Task Listener_Received(IZorboSocket sender, ReceivedEventArgs e) {
            // print
            Console.WriteLine("Server received message.\r\n{0}", JsonSerializer.Serialize(e.Message));

            // echo client message
            sender.Send(e.Message, e.MessageType);
            //sender.Send(e.Message, e.MessageType);
            return Task.CompletedTask;
        }

        #endregion

        #region " ZorboSocket Event Handlers "

        static async Task Client_Connected(IZorboSocket sender, EventArgs _) {
            Console.WriteLine("ZorboSocket connected successfully.");
            // send from ZorboSocket to ZorboSocket
            sender.BeginReceive();
            sender.Send(OBJ1);
            //await TestClientReconnect(sender);
        }

        static Task Client_Rejected(IZorboSocket sender, RejectedEventArgs e) {
            Console.WriteLine("ZorboSocket connection failed: {0}", e.Exception.Message);
            return Task.CompletedTask;
        }

        static Task Client_Exception(IZorboSocket sender, ExceptionEventArgs e) {
            Console.WriteLine("ZorboSocket threw exception: {0}", e.Exception.Message);
            return Task.CompletedTask;
        }

        static async Task Client_Disconnected(IZorboSocket sender, DisconnectEventArgs e) {
            Console.WriteLine("ZorboSocket disconnected.");
            await sender.DisposeAsync();
        }

        static async Task Client_Received(IZorboSocket sender, ReceivedEventArgs e) {
            // read echo from ZorboSocket
            // print
            Console.WriteLine("ZorboSocket received message.\r\n{0}", JsonSerializer.Serialize(e.Message));
            await TestClientReconnect(sender);
        }

        static async Task TestClientReconnect(IZorboSocket sender) {
            // Test: disconnect, wait 5 seconds and connect again
            // validates reuse and exposes exceptions caused during close/dispose
            //
            // remove disconnect event so the socket doesn't get disposed
            await Task.Delay(5000);

            sender.Disconnected -= Client_Disconnected;
            await sender.DisconnectAsync();
            // resubscribe to disconnect event, in case we disconnect for some other reason
            sender.Disconnected += Client_Disconnected;

            await Task.Delay(5000);

            sender.Connect(new Uri($"wss://[::1]:{listener.LocalEndPoint.Port}"));
        }

        #endregion

        static async Task TestZorboSocketUDP() {
            var clientA = new ZorboSocket(SocketProtocol.Udp);

            clientA.Bind(new(IPAddress.IPv6Any, 0));
            clientA.Received += UdpClient_Received;
            clientA.Exception += UdpClient_Exception;
            clientA.BeginReceive();

            var clientB = new ZorboSocket(SocketProtocol.Udp);

            clientB.Bind(new(IPAddress.IPv6Any, 0));
            clientB.Received += UdpClient_Received;
            clientB.Exception += UdpClient_Exception;
            clientB.BeginReceive();

            var clientC = new ZorboSocket(SocketProtocol.Udp);

            clientC.Bind(new(IPAddress.IPv6Any, 0));
            clientC.Received += UdpClient_Received;
            clientC.Exception += UdpClient_Exception;
            clientC.BeginReceive();

            var endpointA = new IPEndPoint(IPAddress.IPv6Loopback, clientA.LocalEndPoint.Port);

            await clientB.SendAsync(OBJ1, endpointA);
            await clientB.CloseAsync();

            await clientC.SendAsync(OBJ1, endpointA);
            await clientC.CloseAsync();
        }

        static async Task UdpClient_Received(IZorboSocket sender, ReceivedEventArgs e) {
            Console.WriteLine(
                "UDP Message from {0}:\r\n{1}{2}", 
                e.RemoteEndPoint,
                e.Message.GetType(),
                JsonSerializer.Serialize(e.Message));
        }

        static async Task UdpClient_Exception(IZorboSocket sender, ExceptionEventArgs e) {
            Console.WriteLine("UDP Exception from {0}: {1}", e.RemoteEndPoint, e.Exception.Message);
        }
    }
}