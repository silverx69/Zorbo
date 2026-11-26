using System.Buffers;
using System.Buffers.Binary;
using System.Diagnostics;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using Zorbo.Data;
using Zorbo.Net.Messages;

namespace Zorbo.Net
{
    public class ZorboSocket : IZorboSocket
    {
        Socket socket;

        Guid sessionGuid;
        Handshake handshake;

        MessageType defaultMsgType = MessageType.Binary;
        MessageType incomingMsgType = MessageType.Binary;

        readonly bool isClient = true;
        readonly bool upgradeRequired;
        volatile bool continueMessage;
        volatile bool isListening;
        volatile bool isReading;
        volatile bool isWriting;
        volatile bool isClosing;

        SslStream sslStream;
        NetworkStream netStream;
        MemoryStream messageStream;

        Queue<QueuedMessage> writeQueue;

        Task activeOpenTask;
        Task activeCloseTask;
        Task activeReadTask;
        Task activeWriteTask;
        Task activeAcceptTask;

        readonly Lock openLock = new();
        readonly Lock readLock = new();
        readonly Lock writeLock = new();
        readonly Lock closeLock = new();

        CancellationTokenSource readTokenSource;
        CancellationTokenSource acceptTokenSource;

        static readonly IPEndPoint EmptyEndPoint = 
            Socket.OSSupportsIPv6 ? new(IPAddress.IPv6Any, 0) : new(IPAddress.Any, 0);

        protected enum Handshake : byte
        {
            Initial,
            Finished
        }

        protected class QueuedMessage
        {
            public object Message { get; private set; }
            
            public MessageType Type { get; private set; }

            public EndPoint EndPoint { get; private set; }

            public QueuedMessage(object msg, EndPoint endpoint, MessageType type) {
                Message = msg;
                EndPoint = endpoint;
                Type = type;
            }
        }

        /// <summary>
        /// Gets the URI representing the remote endpoint of the current connection.
        /// </summary>
        public Uri RemoteUri {
            get;
            protected set;
        }

        public bool IsConnected {
            get {
                if (socket is null || isClosing)
                    return false;
                switch (Protocol) {
                    case SocketProtocol.Udp:
                        return socket.IsBound;
                    default:
                        return socket.Connected;
                }
            }
        }

        public bool IsListening {
            get { return socket is not null && isListening; }
        }

        public bool IsWebSocket { get; set; }

        public bool IsSecureSocket { get; set; }

        /// <summary>
        /// True to parse HTTP requests and raise the HttpRequest event, otherwise false. Default value is true.
        /// </summary>
        public bool ProcessHTTPRequests { get; set; } = true;

        /// <summary>
        /// True to propagate Ping/Pong messages through the Received event handler; otherwise false.
        /// Default value is false. Event handlers do not need to respond to Ping messages; the socket responds automatically.
        /// </summary>
        public bool ReceiveControlMessages { get; set; }

        
        public IMonitor Monitor {
            get;
            protected set;
        }

        /// <summary>
        /// Gets or sets the default <see cref="MessageType"/> for sending data when an explicit message type is not supplied to Send(). 
        /// The socket will still receive either <see cref="MessageType.Text"/> or <see cref="MessageType.Binary"/>.
        /// </summary>
        public MessageType MessageType {
            get { return defaultMsgType; }
            set { defaultMsgType = value; }
        }

        public IMessageConverter Converter {
            get;
            protected set;
        }

        public SocketProtocol Protocol {
            get;
            protected set;
        }

        public IPEndPoint LocalEndPoint {
            get { return socket?.LocalEndPoint as IPEndPoint; }
        }

        public IPEndPoint RemoteEndPoint {
            get { return socket?.RemoteEndPoint as IPEndPoint; }
        }

        public int BufferSize { get; set; } = 16384; //16KB

        /// <summary>
        /// The approximate size, in bytes, of a message before it should be fragmented into multiple frames.
        /// </summary>
        public int FragmentSize { get; set; } = 32768; //32KB

        /// <summary>
        /// The maximum size, in bytes, of any message (the combined size of all frames). 
        /// </summary>
        public int MaxMessageSize { get; set; } = 10485760; //10MB

        /// <summary>
        /// The maximum size, in bytes, of an HTTP request header (includes WebSocket upgrade).
        /// </summary>
        public int MaxRequestHeaderSize { get; set; } = 8192; //8KB

        /// <summary>
        /// The maximum size, in bytes, of an HTTP request content buffer (default is 10MB).
        /// </summary>
        public int MaxRequestContentSize { get; set; } = 10485760; //10MB


        public X509Certificate Certificate { get; set; }

        public RemoteCertificateValidationCallback CertificateCallback { get; set; }


        public ZorboSocket()
            : this(new MessageConverter()) { }

        public ZorboSocket(SocketProtocol protocol)
            : this(protocol, new MessageConverter()) { }

        public ZorboSocket(IMessageConverter converter) 
            : this(SocketProtocol.Tcp, converter) { }

        public ZorboSocket(SocketProtocol protocol, IMessageConverter converter) {
            ArgumentNullException.ThrowIfNull(converter, nameof(converter));
            this.Monitor = new IOMonitor(true);
            this.Protocol = protocol;
            this.Converter = converter;
            CreateSocket();
        }

        // called by Accept()
        protected ZorboSocket(ZorboSocket listener, Socket socket) {
            ArgumentNullException.ThrowIfNull(socket, nameof(socket));
            this.socket = socket;
            this.Monitor = new IOMonitor(true);
            this.BufferSize = listener.BufferSize;
            this.Converter = listener.Converter;
            this.IsWebSocket = listener.IsWebSocket;
            this.upgradeRequired = listener.IsWebSocket;
            this.IsSecureSocket = listener.IsSecureSocket;
            this.isClient = false;
            this.writeQueue = [];
            this.readTokenSource = new CancellationTokenSource();
            this.netStream = new NetworkStream(socket, false);
            this.messageStream = new MemoryStream();
            this.sessionGuid = Guid.NewGuid();
        }

        protected virtual void CreateSocket() {
            isClosing = false;
            activeOpenTask = null;
            activeCloseTask = null;
            writeQueue ??= [];
            acceptTokenSource ??= new CancellationTokenSource();
            readTokenSource ??= new CancellationTokenSource();
            if (Protocol == SocketProtocol.Udp)
                socket ??= SocketExtensions.CreateUdp();
            else
                socket ??= SocketExtensions.CreateTcp();
            socket.SendBufferSize = BufferSize;
            socket.ReceiveBufferSize = BufferSize;
        }

        protected virtual void UpdateUri(EndPoint endpoint = null) {
            endpoint ??= RemoteEndPoint;
            if (IsWebSocket) {
                if (IsSecureSocket)
                    RemoteUri = endpoint.ToUri("wss");
                else
                    RemoteUri = endpoint.ToUri("ws");
            }
            else if (IsSecureSocket)
                RemoteUri = endpoint.ToUri("tcps");
            else
                RemoteUri = endpoint.ToUri("tcp");
        }

        protected virtual Stream GetSocketStream() {
            return (sslStream is null) ? netStream : sslStream;
        }

        #region " Accept "

        public virtual void Bind(IPEndPoint endpoint) {
            CreateSocket();
            socket.Bind(endpoint);  
        }

        public virtual void Listen(int backlog = 100) {
            if (isListening)
                throw new InvalidOperationException("Socket is already listening.");
            isListening = true;
            socket.Listen(backlog);
            BeginAccept();
        }

        public virtual void BeginAccept() {
            activeAcceptTask ??= AcceptLoop();
        }

        protected virtual async Task AcceptLoop() {
            do {
                Socket accept = null;
                ZorboSocket client = null;
                try {
                    accept = await socket.AcceptAsync(acceptTokenSource.Token);
                    client = new ZorboSocket(this, accept);
                    if (IsSecureSocket) {
                        try {
                            client.Certificate = Certificate;
                            await client.AuthenticateAsServer();
                        }
                        catch (Exception ex) {
                            await OnRejected(client, ex);
                            continue;
                        }
                    }
                    client.UpdateUri();
                    await OnAccepted(client);
                }
                catch (OperationCanceledException) {
                    break;
                }
                catch (Exception ex) {
                    if (client is not null)
                        await client.DisposeAsync();

                    else if (accept is not null)
                        await accept.DestroyAsync();

                    await OnException(ex);
                    break;
                }
            }
            while (isListening);
        }

        public virtual async Task<ZorboSocket> AcceptAsync() {
            Socket accept = null;
            try {
                accept = await socket.AcceptAsync(acceptTokenSource.Token);
            }
            catch {
                if (accept is not null)
                    await accept.DestroyAsync();
                throw;
            }

            var client = new ZorboSocket(this, accept);

            if (IsSecureSocket) {
                client.Certificate = Certificate;
                await client.AuthenticateAsServer();
            }

            client.UpdateUri();
            await OnAccepted(client);

            return client;
        }

        #endregion

        #region " Connect "

        public virtual void Connect(Uri uri) {
            ArgumentNullException.ThrowIfNull(uri, nameof(uri));
            
            RemoteUri = uri;
            switch (uri.Scheme) {
                case "tcp":
                    break;
                case "tcps":
                    IsSecureSocket = true;
                    break;
                case "ws":
                    IsWebSocket = true;
                    break;
                case "wss":
                    IsWebSocket = true;
                    IsSecureSocket = true;
                    break;
                default:
                    throw new InvalidOperationException("The supplied URI scheme is not supported.");
            }

            EndPoint endpoint = IPAddress.TryParse(uri.Host, out var ip) ?
                new IPEndPoint(ip, uri.Port) :
                new DnsEndPoint(uri.Host, uri.Port);

            Connect(endpoint);
        }

        public virtual void Connect(string host, int port) {
            ArgumentNullException.ThrowIfNull(host, nameof(host));

            EndPoint endpoint = IPAddress.TryParse(host, out var ip) ?
                new IPEndPoint(ip, port) :
                new DnsEndPoint(host, port);

            UpdateUri(endpoint);
            Connect(endpoint);
        }

        public virtual void Connect(IPAddress address, int port) {
            ArgumentNullException.ThrowIfNull(address, nameof(address));
            Connect(new IPEndPoint(address, port));
        }

        public virtual void Connect(IPEndPoint endpoint) {
            ArgumentNullException.ThrowIfNull(endpoint, nameof(endpoint));
            UpdateUri(endpoint);
            Connect((EndPoint)endpoint);
        }

        protected virtual void Connect(EndPoint endpoint) {
            if (Protocol == SocketProtocol.Udp)
                throw new InvalidOperationException("Operation is not valid on UDP sockets.");
            lock (openLock) {
                if (activeOpenTask is not null && !activeOpenTask.IsCompleted)
                    throw new InvalidOperationException("A connection operation is already in progress.");
                activeOpenTask = ConnectAsyncInternal(endpoint, true);
            }
        }


        public virtual Task ConnectAsync(Uri uri) {
            ArgumentNullException.ThrowIfNull(uri, nameof(uri));

            RemoteUri = uri;
            switch (uri.Scheme) {
                case "tcp":
                    break;
                case "tcps":
                    IsSecureSocket = true;
                    break;
                case "ws":
                    IsWebSocket = true;
                    break;
                case "wss":
                    IsWebSocket = true;
                    IsSecureSocket = true;
                    break;
                default:
                    throw new InvalidOperationException("The supplied URI scheme is not supported.");
            }

            EndPoint endpoint = IPAddress.TryParse(uri.Host, out var ip) ?
                new IPEndPoint(ip, uri.Port) :
                new DnsEndPoint(uri.Host, uri.Port);

            return ConnectAsync(endpoint);
        }

        public virtual Task ConnectAsync(string host, int port) {
            ArgumentNullException.ThrowIfNull(host, nameof(host));

            EndPoint endpoint = IPAddress.TryParse(host, out var ip) ?
                new IPEndPoint(ip, port) :
                new DnsEndPoint(host, port);

            UpdateUri(endpoint);
            return ConnectAsync(endpoint);
        }

        public virtual Task ConnectAsync(IPAddress address, int port) {
            ArgumentNullException.ThrowIfNull(address, nameof(address));
            return ConnectAsync(new IPEndPoint(address, port));
        }

        public virtual Task ConnectAsync(IPEndPoint endpoint) {
            ArgumentNullException.ThrowIfNull(endpoint, nameof(endpoint));
            UpdateUri(endpoint);
            return ConnectAsync((EndPoint)endpoint);
        }

        protected virtual Task ConnectAsync(EndPoint endpoint) {
            if (Protocol == SocketProtocol.Udp)
                throw new InvalidOperationException("Operation is not valid on UDP sockets.");
            lock (openLock) {
                if (activeOpenTask is not null && !activeOpenTask.IsCompleted)
                    throw new InvalidOperationException("A connection operation is already in progress.");
                return activeOpenTask = ConnectAsyncInternal(endpoint, false);
            }
        }

        protected virtual async Task ConnectAsyncInternal(EndPoint endpoint, bool @event) {
            CreateSocket();
            handshake = Handshake.Initial;
            sessionGuid = Guid.NewGuid();

            using var cts = new CancellationTokenSource(TimeSpan.FromMinutes(1L));

            try {
                await socket.ConnectAsync(endpoint, cts.Token);

                netStream = new NetworkStream(socket, false);
                messageStream = new MemoryStream();

                if (IsSecureSocket)
                    await AuthenticateAsClient();

                if (IsWebSocket) {
                    await SendWebSocketUpgrade();
                    await ReadWebSocketAcceptAsync();
                }
            }
            catch(OperationCanceledException) {
                var ex = new TimeoutException();
                await CloseAsync();
                await OnRejected(ex);
                if (@event) return;
                throw ex;
            }
            catch (Exception ex) {
                await CloseAsync();
                await OnRejected(ex);
                if (@event) return;
                throw;
            }
            await OnConnected();
        }

        #endregion

        #region " SSL / TLS "

        protected virtual async Task AuthenticateAsServer() {
            if (sslStream is not null)
                throw new InvalidOperationException("TLS has already been activated on this socket.");

            socket.Blocking = true;

            sslStream = new SslStream(netStream, true);
            await sslStream.AuthenticateAsServerAsync(Certificate);
        }

        protected virtual async Task AuthenticateAsClient() {
            if (sslStream is not null)
                throw new InvalidOperationException("TLS has already been activated on this Socket.");

            socket.Blocking = true;

            if (CertificateCallback is null)
                sslStream = new SslStream(netStream, true);
            else
                sslStream = new SslStream(netStream, true, CertificateCallback);

            await sslStream.AuthenticateAsClientAsync(RemoteUri.Host);
        }

        #endregion

        #region " WebSocket Handshake "

        protected virtual Task SendWebSocketUpgrade(params KeyValuePair<string, string>[] headers) {
            return SendAsync((Raw)HttpHelper.UpgradeWebSocketHeaderBytes(RemoteUri, sessionGuid, headers));
        }

        protected virtual Task SendWebSocketAccept(params KeyValuePair<string, string>[] headers) {
            return SendAsync((Raw)HttpHelper.AcceptWebSocketHeaderBytes(sessionGuid, headers));
        }

        #endregion

        #region " Send "

        public virtual void Send(object msg) {
            Send(msg, MessageType);
        }

        public virtual void Send(object msg, MessageType type) {
            if (Protocol == SocketProtocol.Udp)
                throw new InvalidOperationException("When sending UDP datagrams an endpoint is required.");
            Send(msg, null, type);
        }

        public virtual void Send(object msg, EndPoint endpoint) {
            Send(msg, endpoint, MessageType);
        }

        public virtual void Send(object msg, EndPoint endpoint, MessageType type) {
            lock (writeLock) {
                if (isWriting) {
                    writeQueue.Enqueue(new QueuedMessage(msg, endpoint, type));
                    return;
                }
                isWriting = true;
                activeWriteTask = SendAsyncInternal(msg, endpoint, type, true);
            }
        }

        public virtual Task SendAsync(object msg) {
            return SendAsync(msg, MessageType);
        }

        public virtual Task SendAsync(object msg, MessageType type) {
            if (Protocol == SocketProtocol.Udp)
                throw new InvalidOperationException("When sending UDP datagrams an endpoint is required.");
            return SendAsync(msg, null, type);
        }

        public virtual Task SendAsync(object msg, EndPoint endpoint) {
            return SendAsync(msg, endpoint, MessageType);
        }

        public virtual Task SendAsync(object msg, EndPoint endpoint, MessageType type) {
            lock (writeLock) {
                if (isWriting) {
                    writeQueue.Enqueue(new QueuedMessage(msg, endpoint, type));
                    return activeWriteTask;
                }
                isWriting = true;
                return activeWriteTask = SendAsyncInternal(msg, endpoint, type, false);
            }
        }

        protected virtual async Task SendAsyncInternal(object msg, EndPoint endpoint, MessageType type, bool @event) {
            try {
                do {
                    await Write(msg, endpoint, type);

                    lock (writeLock) {
                        if (writeQueue.TryDequeue(out var queued)) {
                            msg = queued.Message;
                            type = queued.Type;
                            endpoint = queued.EndPoint;
                        }
                        else isWriting = false;
                    }
                }
                while (isWriting && IsConnected);
            }
            catch (IOException) when (isClosing) { }
            catch (Exception ex) {
                await OnException(ex);
                if (@event) return;
                throw;
            }
        }

        protected virtual async Task Write(object msg, EndPoint endpoint, MessageType type) {
            if (Protocol == SocketProtocol.Udp) {
                using var writer = new ZBinaryWriter();
                if (msg is Raw raw)
                    await writer.WriteAsync(raw.Data.AsMemory(raw.Index, raw.Count));
                else
                    await Converter.WriteAsync(writer, msg, type);

                await WriteDgram(writer, endpoint);
            }
            else if (msg is Raw raw) {
                await GetSocketStream().WriteAsync(raw.Data.AsMemory(raw.Index, raw.Count));
            }
            else {
                OpCode opCode;
                using var writer = new ZBinaryWriter();

                if (msg is Close close) {
                    opCode = OpCode.Close;
                    await writer.WriteBigEndianAsync((ushort)close.Status);
                }
                else if (msg is Ping ping) {
                    opCode = OpCode.Ping;
                    await writer.WriteAsync(ping.Data);
                }
                else if (msg is Pong pong) {
                    opCode = OpCode.Pong;
                    await writer.WriteAsync(pong.Data);
                }
                else {
                    opCode = (type == MessageType.Binary) ? OpCode.Binary : OpCode.Text;
                    await Converter.WriteAsync(writer, msg, type);
                }

                await WriteFrame(writer, opCode);
            }
        }

        protected virtual async Task WriteDgram(ZBinaryWriter writer, EndPoint endpoint) {
            writer.Position = 0;
            Monitor.AddOutput(await socket.SendToAsync(await writer.ToArrayAsync(), endpoint));
        }

        protected virtual async Task WriteFrame(ZBinaryWriter writer, OpCode opCode) {
            var frame = new Frame() {
                OpCode = opCode,
                IsMasked = isClient,
                Payload = ArrayPool<byte>.Shared.Rent(FragmentSize)
            };
            try {
                var stream = GetSocketStream();
                if (stream is null) return;

                using var frameWriter = new ZBinaryWriter();

                writer.Position = 0;
                while (writer.Remaining > FragmentSize) {
                    frame.Length = FragmentSize;

                    await writer.BaseStream.ReadExactlyAsync(frame.Payload);

                    frame.IsFinal = writer.Remaining == 0;

                    frameWriter.Clear();
                    await FrameReader.WriteAsync(frameWriter, frame);

                    frameWriter.Position = 0;
                    await frameWriter.BaseStream.CopyToAsync(stream);

                    Monitor.AddOutput(frame.TotalSize);
                    frame.OpCode = OpCode.Continuation;
                }

                if (writer.Remaining > 0) {                    
                    frame.Length = writer.Remaining;
                    await writer.BaseStream.ReadExactlyAsync(frame.Payload.AsMemory(0, (int)frame.Length));

                    frame.IsFinal = true;

                    frameWriter.Clear();
                    await FrameReader.WriteAsync(frameWriter, frame);

                    frameWriter.Position = 0;
                    await frameWriter.BaseStream.CopyToAsync(stream);

                    Monitor.AddOutput(frame.TotalSize);
                }
            }
            finally { ArrayPool<byte>.Shared.Return(frame.Payload); }
        }

        #endregion

        #region " Receive "

        public virtual void Receive() {
            lock (readLock) {
                if (isReading)
                    throw new InvalidOperationException("Receive loop already initiated.");
                isReading = true;
                activeReadTask = ReceiveLoop();
            }
        }

        protected virtual async Task ReceiveLoop() {
            try {
                do {
                    if (await ReceiveAsyncInternal() == null)
                        break;
                }
                while (isReading && IsConnected);
            }
            catch (Exception ex) { await OnException(ex); }
        }

        public virtual Task<MessageResult> ReceiveAsync() {
            lock (readLock) {
                if (isReading)
                    throw new InvalidOperationException("Receive loop already initiated.");
                //intentionally not assigning to activeReadTask here;
                return ReceiveAsyncInternal();
            }
        }

        protected virtual Task<MessageResult> ReceiveAsyncInternal() {
            if (Protocol == SocketProtocol.Udp)
                return ReadFromDgramAsync();
            else
                return ReadFromStreamAsync();
        }

        protected virtual async Task<MessageResult> ReadFromDgramAsync() {
            incomingMsgType = MessageType;
            byte[] buffer = ArrayPool<byte>.Shared.Rent(BufferSize);
            try {
                do {
                    var result = await socket.ReceiveFromAsync(buffer, EmptyEndPoint, readTokenSource.Token);

                    if (result.ReceivedBytes == 0) {
                        //exception? log?
                        continue;
                    }

                    Monitor.AddInput(result.ReceivedBytes);

                    using var reader = new ZBinaryReader();
                    await reader.BaseStream.WriteAsync(buffer.AsMemory(0, result.ReceivedBytes));

                    reader.Position = 0;

                    var messageResult = await Converter.ReadAsync(reader, incomingMsgType);

                    await OnMessageReceived(messageResult, result.RemoteEndPoint);

                    return messageResult;
                }
                while (IsConnected);
            }
            catch (OperationCanceledException) { }
            finally { ArrayPool<byte>.Shared.Return(buffer); }

            return null;
        }

        protected virtual async Task<MessageResult> ReadFromStreamAsync() {
            using var reader = new ZBinaryReader(GetSocketStream(), true);
            do {
                var result = await ReadMessageAsync(reader);
                if (result is null) return null;

                if (result.Message is Ping ping) {
                    Send((Pong)ping.Data);
                    if (!ReceiveControlMessages)
                        continue;
                }

                if (result.Message is Pong && !ReceiveControlMessages)
                    continue;

                await OnMessageReceived(result, RemoteEndPoint);

                return result;
            }
            while (IsConnected);

            return null;
        }

        readonly byte[] FirstTwoBytes = new byte[2];

        protected virtual async Task<Frame> ReadFrameHeaderAsync(ZBinaryReader reader) {
            try {
                do {
                    // this is generally where the socket will be sitting when no work is being done
                    // ReadExactlyAsync sometimes throws EndOfStreamException when closing the socket
                    // await reader.ReadExactlyAsync(FirstTwoBytes, readTokenSource.Token);

                    // the read method below will always throw the OperationCanceledException,
                    // but it can sometimes read 1 byte so we'll guard against that with a simple loop
                    int total = 0;
                    do {
                        int count = await reader.ReadAsync(FirstTwoBytes, total, 2 - total, readTokenSource.Token);
                        if (count == 0) {
                            Disconnect(CloseStatus.EndpointUnavailable);
                            return null;
                        }
                        total += count;
                    }
                    while (total != 2);

                    if (handshake == Handshake.Initial) {
                        if (!isClient && (upgradeRequired || !IsWebSocket)) {
                            switch (BinaryPrimitives.ReadUInt16LittleEndian(FirstTwoBytes)) {
                                case 17735: // GE
                                case 17736: // HE
                                case 20304: // PO
                                    await ReadHttpRequestAsync(FirstTwoBytes, reader);
                                    continue;
                                default:
                                    break;
                            }
                        }
                    }

                    // if we fall through from websocket upgrade, assume it's a TCP socket
                    if (upgradeRequired) {
                        // true if the listener is websocket only and a peer sends data before an upgrade
                        Disconnect(CloseStatus.PolicyViolation);
                        return null;
                    }

                    handshake = Handshake.Finished;

                    return await FrameReader.ReadHeaderAsync(FirstTwoBytes, reader);
                }
                while (IsConnected);
            }
            catch (OperationCanceledException) { }
            return null;
        }

        protected virtual async Task<MessageResult> ReadMessageAsync(ZBinaryReader reader) {
            try {
                do {
                    var frame = await ReadFrameHeaderAsync(reader);
                    if (frame is null) 
                        return null;

                    // isClient is false when the listener created the socket
                    // so if !isClient then read data should be masked
                    if (!isClient && !frame.IsMasked) {
                        Disconnect(CloseStatus.ProtocolError);
                        return null;
                    }

                    // while the websocket RFC doesn't specify a maximum length
                    // having an upper bound prevents a peer from sending an infinitely long message
                    // Note: FragmentSize cannot be enforced here, 
                    //       different websocket implementations may fragment frames based on different rules
                    if (frame.Length + messageStream.Length > MaxMessageSize) {
                        Disconnect(CloseStatus.MessageTooBig);
                        return null;
                    }

                    switch (frame.OpCode) {
                        case OpCode.Text:
                        case OpCode.Binary: {
                            if (continueMessage) {
                                // error: opcode must be 0x00
                                Disconnect(CloseStatus.ProtocolError);
                                return null;
                            }
                            else {
                                incomingMsgType = frame.IsBinary ? MessageType.Binary : MessageType.Text;

                                await FrameReader.ReadPayloadAsync(reader, frame, readTokenSource.Token);
                                await messageStream.WriteAsync(frame.Payload);

                                if (frame.IsFinal) {
                                    continueMessage = false;
                                    messageStream.Position = 0;

                                    using var messageReader = new ZBinaryReader(messageStream, true);
                                    var result = await Converter.ReadAsync(messageReader, incomingMsgType);

                                    messageStream.SetLength(0);
                                    return result;
                                }
                                else continueMessage = true;
                            }
                            break;
                        }
                        case OpCode.Continuation: {
                            if (!continueMessage) {
                                // error: must receive text/binary opcode first
                                Disconnect(CloseStatus.ProtocolError);
                                return null;
                            }
                            else {
                                await FrameReader.ReadPayloadAsync(reader, frame, readTokenSource.Token);
                                await messageStream.WriteAsync(frame.Payload);

                                if (frame.IsFinal) {
                                    continueMessage = false;
                                    messageStream.Position = 0;

                                    using var messageReader = new ZBinaryReader(messageStream, true);
                                    var result = await Converter.ReadAsync(messageReader, incomingMsgType);

                                    messageStream.SetLength(0);
                                    return result;
                                }
                            }
                            break;
                        }
                        case OpCode.Ping: {
                            if (frame.Length > 127) {
                                Disconnect(CloseStatus.MessageTooBig);
                                return null;
                            }
                            await FrameReader.ReadPayloadAsync(reader, frame, readTokenSource.Token);
                            return new((Ping)frame.Payload);
                        }
                        case OpCode.Pong: {
                            if (frame.Length > 127) {
                                Disconnect(CloseStatus.MessageTooBig);
                                return null;
                            }
                            await FrameReader.ReadPayloadAsync(reader, frame, readTokenSource.Token);
                            return new((Pong)frame.Payload);
                        }
                        case OpCode.Close: {
                            if (frame.Length > 127) {
                                Disconnect(CloseStatus.MessageTooBig);
                                return null;
                            }
                            await FrameReader.ReadPayloadAsync(reader, frame, readTokenSource.Token);
                            if (frame.Length >= 2) {
                                using var messageReader = new ZBinaryReader(frame.Payload);
                                Disconnect((CloseStatus)await messageReader.ReadUInt16BigEndianAsync());
                            }
                            else Disconnect();
                            return null;
                        }
                        default://don't handle any other opcodes
                            Disconnect(CloseStatus.InvalidMessageType);
                            return null;
                    }
                }
                while (IsConnected);
            }
            catch (OperationCanceledException) { }
            return null;
        }

        protected virtual async Task ReadHttpRequestAsync(byte[] firstTwoBytes, ZBinaryReader reader) {
            try {
                var sb = ReadHttpHeaderAsync(firstTwoBytes, reader);
                if (sb is null) return;

                var request = HttpHelper.ParseRequestHeaders(sb.ToString());

                if (request.Headers.TryGetValue("CONNECTION", out _) &&
                    request.Headers.TryGetValue("UPGRADE", out _) &&
                    request.Headers.TryGetValue("SEC-WEBSOCKET-KEY", out string key)) {

                    await ReadWebSocketUpgradeAsync(reader, request, key);
                    return;
                }

                if (!ProcessHTTPRequests) {
                    Disconnect(CloseStatus.InvalidPayloadData);
                    return;
                }

                using var content = new ZBinaryReader();

                if (request.Headers.TryGetValue("CONTENT-LENGTH", out string len)) {

                    if (int.TryParse(len, out int length)) {

                        if (length > MaxRequestContentSize) {
                            Disconnect(CloseStatus.MessageTooBig);
                            return;
                        }

                        byte[] buffer = await reader.ReadBytesAsync(length, readTokenSource.Token);
                        await content.BaseStream.WriteAsync(buffer);
                    }
                    else {
                        Disconnect(CloseStatus.InvalidPayloadData);
                        return;
                    }
                }

                await OnHttpRequestReceived(content, request);
            }
            catch (OperationCanceledException) { }
        }

        protected virtual async Task ReadWebSocketUpgradeAsync(ZBinaryReader reader, RequestMetadata request, string key) {
            if (string.IsNullOrEmpty(key)) {
                Disconnect(CloseStatus.ProtocolError);
                return;
            }

            try {
                sessionGuid = new Guid(Convert.FromBase64String(key));
            }
            catch {
                sessionGuid = Guid.Empty;
                Disconnect(CloseStatus.ProtocolError);
                return;
            }

            if (sessionGuid == Guid.Empty) {
                Disconnect(CloseStatus.ProtocolError);
                return;
            }

            KeyValuePair<string, string>[] my_headers;

            if (!request.Headers.TryGetValue("ORIGIN", out string origin))
                my_headers = [];
            else {
                my_headers = [
                    new("Access-Control-Allow-Origin", origin),
                    new("Access-Control-Allow-Credentials", "true"),
                    new("Access-Control-Allow-Headers", "content-type")
                ];
            }

            IsWebSocket = true;
            handshake = Handshake.Finished;

            UpdateUri();
            await SendWebSocketAccept(my_headers);
        }

        // This is called from ConnectAsyncInternal()
        protected virtual async Task ReadWebSocketAcceptAsync() {
            Debug.Assert(activeReadTask is null);
            using var reader = new ZBinaryReader(GetSocketStream(), true);

            var sb = ReadHttpHeaderAsync(reader);
            if (sb is null) return;

            if (IsValidWebSocketAccept(sb))
                handshake = Handshake.Finished;
            else 
                Disconnect(CloseStatus.ProtocolError);
        }

        protected virtual bool IsValidWebSocketAccept(StringBuilder sb) {
            var response = HttpHelper.ParseResponseHeaders(sb.ToString());
            if (response.Protocol.StartsWith("HTTP") &&
                response.Code == HttpStatusCode.SwitchingProtocols &&
                response.Headers.TryGetValue("UPGRADE", out string upgrade) &&
                response.Headers.TryGetValue("CONNECTION", out string connection) &&
                response.Headers.TryGetValue("SEC-WEBSOCKET-ACCEPT", out string keyHash) &&
                upgrade.Equals("websocket", StringComparison.OrdinalIgnoreCase) &&
                connection.Equals("upgrade", StringComparison.OrdinalIgnoreCase) &&
                keyHash == HttpHelper.GetAcceptKeyHash(sessionGuid)) 
                return true;
            return false;
        }

        protected virtual StringBuilder ReadHttpHeaderAsync(ZBinaryReader reader) {
            try {
                var sb = new StringBuilder();
                while (IsConnected) {
                    sb.Append(reader.ReadChar());
                    if (sb.Length > MaxRequestHeaderSize) {
                        Disconnect(CloseStatus.MessageTooBig);
                        return null;
                    }
                    else if (sb.EndsWith("\r\n\r\n"))
                        return sb;
                }
            }
            catch (OperationCanceledException) { }
            return null;
        }

        protected virtual StringBuilder ReadHttpHeaderAsync(byte[] firstTwoBytes, ZBinaryReader reader) {
            try {
                var sb = new StringBuilder();
                sb.Append(reader.Encoding.GetString(firstTwoBytes));
                while (IsConnected) {
                    sb.Append(reader.ReadChar());
                    if (sb.Length > MaxRequestHeaderSize) {
                        Disconnect(CloseStatus.MessageTooBig);
                        return null;
                    }
                    else if (sb.EndsWith("\r\n\r\n"))
                        return sb;
                }
            }
            catch (OperationCanceledException) { }
            return null;
        }

        #endregion

        #region " Event Emitters "

        protected virtual async Task OnAccepted(ZorboSocket client) {
            await (Accepted?.Invoke(this, new(client)) ?? Task.CompletedTask);
        }

        // Client-side rejected (Connect failed)
        protected virtual async Task OnRejected(Exception ex) {
            await (Rejected?.Invoke(this, new(this, ex)) ?? Task.CompletedTask);
        }

        // Server-side rejected (Accept / Authenticate failed)
        protected virtual async Task OnRejected(ZorboSocket client, Exception ex) {
            await client.DisposeAsync();
            await (Rejected?.Invoke(this, new(client, ex)) ?? Task.CompletedTask);
        }

        protected virtual async Task OnConnected() {
            await (Connected?.Invoke(this, EventArgs.Empty) ?? Task.CompletedTask);
        }

        protected virtual async Task OnControlReceived(object message) {
            await (Received?.Invoke(this, new(0, message, MessageType.Binary)) ?? Task.CompletedTask);
        }

        protected virtual async Task OnMessageReceived(MessageResult result, EndPoint remoteEp) {
            await (Received?.Invoke(this, new(result.Id, result.Message, incomingMsgType, remoteEp)) ?? Task.CompletedTask);
        }

        protected virtual async Task OnHttpRequestReceived(ZBinaryReader content, RequestMetadata request) {
            content.Position = 0;
            await (HttpRequest?.Invoke(this, new(request, content)) ?? Task.CompletedTask);
        }

        protected virtual Task OnException(Exception ex, CloseStatus closeStatus) {
            return OnException(ex, true, closeStatus);
        }

        protected virtual async Task OnException(Exception ex, bool close = true, CloseStatus closeStatus = CloseStatus.InternalServerError) {
            if (close && !isClosing) Disconnect(closeStatus);
            await (Exception?.Invoke(this, new(ex)) ?? Task.CompletedTask);
        }

        protected virtual async Task OnDisconnected(CloseStatus status) {
            await (Disconnected?.Invoke(this, new(status)) ?? Task.CompletedTask);
        }

        #endregion

        #region " Disconnect "

        public virtual void Disconnect() {
            Disconnect(CloseStatus.NormalClosure);
        }

        public virtual void Disconnect(CloseStatus status) {
            lock (closeLock)
                activeCloseTask ??= DisconnectAsyncInternal(status);
        }

        public virtual Task DisconnectAsync() {
            return DisconnectAsync(CloseStatus.NormalClosure);
        }

        public virtual Task DisconnectAsync(CloseStatus status) {
            lock (closeLock)
                return activeCloseTask ??= DisconnectAsyncInternal(status);
        }

        protected virtual async Task DisconnectAsyncInternal(CloseStatus status) {
            if (Protocol == SocketProtocol.Udp)
                await CloseAsync();
            else {
                if (IsConnected &&
                    // caller is averting the close handshake
                    status != CloseStatus.Empty &&
                    // socket read returned 0, no point trying to send
                    status != CloseStatus.EndpointUnavailable) {
                    isClosing = true;
                    await SendAsync(new Close(status));
                }
                await CloseAsync();
                await OnDisconnected(status);
            }
        }

        #endregion

        #region " Close "

        public virtual void Close() {
            CloseAsync().Wait();
        }

        public virtual async Task CloseAsync() {
            isClosing = true;
            isListening = false;
            isReading = false;

            if (acceptTokenSource is not null)
                await acceptTokenSource.CancelAsync();

            if (readTokenSource is not null)
                await readTokenSource.CancelAsync();

            if (activeWriteTask is not null) {
                try {
                    await activeWriteTask;
                }
                catch (Exception ex) {
                    await OnException(ex, false);
                }
                activeWriteTask = null;
            }

            if (socket is not null) {
                await socket.DestroyAsync();
                socket = null;
            }

            acceptTokenSource?.Dispose();
            acceptTokenSource = null;

            readTokenSource?.Dispose();
            readTokenSource = null;

            if (sslStream is not null)
                await sslStream.DisposeAsync();
            sslStream = null;

            if (netStream is not null)
                await netStream.DisposeAsync();
            netStream = null;

            if (messageStream is not null)
                await messageStream.DisposeAsync();
            messageStream = null;

            Monitor.Reset();

            handshake = Handshake.Initial;
            continueMessage = false;
            incomingMsgType = MessageType.Binary;

            lock (writeLock) {
                isWriting = false;
                writeQueue?.Clear();
                writeQueue = null;
            }
        }

        #endregion

        public virtual void Dispose() {
            ClearEvents();
            Close();
            if (isClient) {
                Certificate?.Dispose();
                Certificate = null;
            }
            GC.SuppressFinalize(this);
        }

        public virtual async ValueTask DisposeAsync() {
            ClearEvents();
            await CloseAsync();
            if (isClient) {
                Certificate?.Dispose();
                Certificate = null;
            }
            GC.SuppressFinalize(this);
        }

        private void ClearEvents() {
            Accepted = null;
            Rejected = null;
            Connected = null;
            Received = null;
            HttpRequest = null;
            Exception = null;
            Disconnected = null;
        }

        public event SocketEventHandler<AcceptEventArgs> Accepted;
        public event SocketEventHandler<RejectedEventArgs> Rejected;
        public event SocketEventHandler<EventArgs> Connected;
        public event SocketEventHandler<ReceivedEventArgs> Received;
        public event SocketEventHandler<HttpRequestEventArgs> HttpRequest;
        public event SocketEventHandler<ExceptionEventArgs> Exception;
        public event SocketEventHandler<DisconnectEventArgs> Disconnected;
    }
}