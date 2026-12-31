using System.Buffers;
using System.Buffers.Binary;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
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
        volatile bool isListening;
        volatile bool isReading;
        volatile bool isWriting;
        volatile bool isClosing;

        volatile bool noMaskEnabled;
        volatile bool continueMessage;

        SslStream sslStream;
        NetworkStream netStream;
        MemoryStream messageStream;

        Queue<QueuedMessage> writeQueue;

        Task activeOpenTask;
        Task activeCloseTask;
        Task activeReadTask;
        Task activeWriteTask;
        Task activeAcceptTask;

        readonly Lock acceptLock = new();
        readonly Lock openLock = new();
        readonly Lock readLock = new();
        readonly Lock writeLock = new();
        readonly Lock closeLock = new();

        TaskCompletionSource disconnectTcs;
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
        public bool AllowHTTPRequests { get; set; } = true;

        /// <summary>
        /// True to propagate Ping/Pong messages through the Received event handler; otherwise false.
        /// Default value is false. Event handlers do not need to respond to Ping messages; the socket responds automatically.
        /// </summary>
        public bool ReadControlMessages { get; set; }

        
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
            this.Converter = listener.Converter;
            this.sessionGuid = Guid.NewGuid();
            
            this.isClient = false;
            this.writeQueue = [];
            this.netStream = new NetworkStream(socket, false);
            this.messageStream = new MemoryStream();
            this.readTokenSource = new CancellationTokenSource();
            this.disconnectTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
            
            this.IsWebSocket = listener.IsWebSocket;
            this.IsSecureSocket = listener.IsSecureSocket;
            this.AllowHTTPRequests = listener.AllowHTTPRequests;
            this.ReadControlMessages = listener.ReadControlMessages;
            this.BufferSize = listener.BufferSize;
            this.FragmentSize = listener.FragmentSize;
            this.MaxMessageSize = listener.MaxMessageSize;
            this.MaxRequestHeaderSize = listener.MaxRequestHeaderSize;
            this.MaxRequestContentSize = listener.MaxRequestContentSize;
        }

        protected virtual void CreateSocket() {
            isClosing = false;
            activeOpenTask = null;
            activeCloseTask = null;
            continueMessage = false;
            writeQueue ??= [];
            acceptTokenSource ??= new CancellationTokenSource();
            readTokenSource ??= new CancellationTokenSource();
            disconnectTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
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
            return (sslStream is not null) ? 
                sslStream : 
                netStream ?? throw new ObjectDisposedException(nameof(socket));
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
        }

        public virtual void BeginAccept() {
            lock (acceptLock) {
                if (activeAcceptTask != null)
                    throw new InvalidOperationException("Accept loop has already been initiated.");
                activeAcceptTask = AcceptLoop();
            }
        }

        protected virtual async Task AcceptLoop() {
            Socket accept = null;
            ZorboSocket client = null;
            try {
                do {
                    accept = await socket.AcceptAsync(acceptTokenSource.Token);
                    client = new ZorboSocket(this, accept);

                    if (IsSecureSocket) {
                        client.Certificate = Certificate;
                        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10L));
                        try {
                            await client.AuthenticateAsServer(cts.Token);
                        }
                        catch (Exception ex) {
                            OnRejected(client, ex);
                            continue;
                        }
                    }

                    client.UpdateUri();
                    OnAccepted(client);

                    client = null;
                }
                while (isListening);
            }
            catch (OperationCanceledException) { }
            catch (Exception ex) {
                if (client is not null)
                    await client.DisposeAsync();

                else if (accept is not null)
                    await accept.DestroyAsync();

                OnException(ex);
            }
        }

        public virtual Task<IZorboSocket> AcceptAsync() {
            lock (acceptLock) {
                if (activeAcceptTask != null)
                    throw new InvalidOperationException("Accept loop has already been initiated.");
                return AcceptAsyncInternal();
            }
        }

        protected virtual async Task<IZorboSocket> AcceptAsyncInternal() {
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
                using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10L));
                await client.AuthenticateAsServer(cts.Token);
            }

            client.UpdateUri();
            OnAccepted(client);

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
                    await SendWebSocketUpgrade([new("Sec-WebSocket-Extensions", "no-masking")]);
                    await ReadWebSocketAcceptAsync();
                }
                else noMaskEnabled = true;

                OnConnected();
            }
            catch(OperationCanceledException) {
                var ex = new TimeoutException();
                await CloseAsync();
                OnRejected(ex);
                if (@event) return;
                throw ex;
            }
            catch (Exception ex) {
                await CloseAsync();
                OnRejected(ex);
                if (@event) return;
                throw;
            }
        }

        #endregion

        #region " SSL / TLS "

        protected virtual async Task AuthenticateAsServer(CancellationToken cancellationToken = default) {
            if (sslStream is not null)
                throw new InvalidOperationException("TLS has already been activated on this socket.");

            socket.Blocking = true;

            var options = new SslServerAuthenticationOptions() {
                ServerCertificate = Certificate,
                ClientCertificateRequired = false,
                EnabledSslProtocols = SslProtocols.Tls12 | SslProtocols.Tls13,
                CertificateRevocationCheckMode = X509RevocationMode.NoCheck
            };

            sslStream = new SslStream(netStream, true);

            await sslStream.AuthenticateAsServerAsync(options, cancellationToken);
        }

        protected virtual async Task AuthenticateAsClient(CancellationToken cancellationToken = default) {
            if (sslStream is not null)
                throw new InvalidOperationException("TLS has already been activated on this Socket.");

            socket.Blocking = true;

            var options = new SslClientAuthenticationOptions() {
                TargetHost = RemoteUri.Host,
                EnabledSslProtocols = SslProtocols.Tls12 | SslProtocols.Tls13,
                CertificateRevocationCheckMode = X509RevocationMode.NoCheck
            };

            if (CertificateCallback is null)
                sslStream = new SslStream(netStream, true);
            else
                sslStream = new SslStream(netStream, true, CertificateCallback);

            await sslStream.AuthenticateAsClientAsync(options, cancellationToken);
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
                if (!IsConnected)
                    throw new InvalidOperationException("Socket is not connected, or when sending UDP datagrams the socket is not bound.");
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
                if (!IsConnected)
                    throw new InvalidOperationException("Socket is not connected, or when sending UDP datagrams the socket is not bound.");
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
                    await WriteAsync(msg, endpoint, type);

                    lock (writeLock) {
                        if (writeQueue is null || !writeQueue.TryDequeue(out var queued)) {
                            isWriting = false;
                            return;
                        }
                        msg = queued.Message;
                        type = queued.Type;
                        endpoint = queued.EndPoint;
                    }
                }
                while (true);
            }
            catch (IOException) when (isClosing) { }
            catch (Exception ex) { 
                OnException(ex);
                if (@event) return;
                throw;
            }
        }

        protected virtual async Task WriteAsync(object msg, EndPoint endpoint, MessageType type) {
            try {
                if (Protocol == SocketProtocol.Udp) {
                    using var writer = new ZBinaryWriter();
                    if (msg is Raw raw)
                        await writer.WriteAsync(raw.Data.AsMemory(raw.Index, raw.Count));
                    else
                        await Converter.WriteAsync(writer, msg, type);

                    await WriteDgramAsync(writer, endpoint);
                }
                else if (msg is Raw raw) {
                    await GetSocketStream().WriteAsync(raw.Data.AsMemory(raw.Index, raw.Count));
                    Monitor.AddOutput(raw.Count);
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

                    await WriteMessageAsync(writer, opCode);
                }
            }
            catch (IOException) when (isClosing) { }
            catch (Exception ex) { OnException(ex); }
        }

        protected virtual async Task WriteDgramAsync(ZBinaryWriter writer, EndPoint endpoint) {
            writer.Position = 0;
            try {
                Monitor.AddOutput(await socket.SendToAsync(await writer.ToArrayAsync(), endpoint));
            }
            catch (IOException) when (isClosing) { }
            catch (Exception ex) { OnException(ex); }
        }

        protected virtual async Task WriteMessageAsync(ZBinaryWriter writer, OpCode opCode) {
            var frame = new Frame() {
                OpCode = opCode,
                IsMasked = isClient && !noMaskEnabled,
                Payload = ArrayPool<byte>.Shared.Rent(FragmentSize)
            };
            try {
                using var frameWriter = new ZBinaryWriter(GetSocketStream(), true);

                writer.Position = 0;
                while (writer.Remaining > FragmentSize) {
                    frame.Length = FragmentSize;

                    await writer.BaseStream.ReadExactlyAsync(frame.Payload.AsMemory(0, FragmentSize));

                    frame.IsFinal = writer.Remaining == 0;

                    await FrameReader.WriteAsync(frameWriter, frame);

                    Monitor.AddOutput(frame.TotalSize);
                    frame.OpCode = OpCode.Continuation;
                }

                frame.Length = writer.Remaining;
                frame.IsFinal = true;

                if (frame.Length > 0)
                    await writer.BaseStream.ReadExactlyAsync(frame.Payload.AsMemory(0, (int)frame.Length));

                await FrameReader.WriteAsync(frameWriter, frame);

                Monitor.AddOutput(frame.TotalSize);
            }
            catch (IOException) when (isClosing) { }
            catch (Exception ex) { OnException(ex); }
            finally { ArrayPool<byte>.Shared.Return(frame.Payload); }
        }

        #endregion

        #region " Receive "

        public virtual void BeginReceive() {
            lock (readLock) {
                if (isReading)
                    throw new InvalidOperationException("Receive loop has already been initiated.");

                if (activeReadTask is not null && !activeReadTask.IsCompleted)
                    throw new InvalidOperationException("An asynchronous receive operation is already in progress.");

                isReading = true;
                activeReadTask = ReceiveLoop();
            }
        }

        protected virtual async Task ReceiveLoop() {
            do {
                if (await ReceiveAsyncInternal() == null)
                    break;
            }
            while (isReading);
        }

        public virtual Task<MessageResult> ReceiveAsync() {
            lock (readLock) {
                if (isReading)
                    throw new InvalidOperationException("Receive loop has already been initiated.");

                Task<MessageResult> newTask;

                if (activeReadTask is not null && !activeReadTask.IsCompleted)
                    newTask = activeReadTask
                        .ContinueWith((t) => ReceiveAsyncInternal(), TaskScheduler.Default)
                        .Unwrap();
                else 
                    newTask = ReceiveAsyncInternal();

                activeReadTask = newTask;
                return newTask;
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

                    OnMessageReceived(messageResult, result.RemoteEndPoint);

                    return messageResult;
                }
                while (true);
            }
            catch (OperationCanceledException) { }
            catch (Exception ex) { OnException(ex); }
            finally { ArrayPool<byte>.Shared.Return(buffer); }
            return null;
        }

        protected virtual async Task<MessageResult> ReadFromStreamAsync() {
            try {
                using var reader = new ZBinaryReader(GetSocketStream(), true);
                do {
                    var result = await ReadMessageAsync(reader);
                    if (result is null)
                        return null;

                    if (result.Message is ControlMessage) {

                        if (result.Message is Close close) {
                            disconnectTcs.TrySetResult();
                            DisconnectRequest(close.Status);
                            return null;
                        }

                        if (result.Message is Ping ping)
                            Send((Pong)ping.Data);

                        if (!ReadControlMessages) 
                            continue;
                    }

                    OnMessageReceived(result, RemoteEndPoint);

                    return result;
                }
                while (true);
            }
            catch (OperationCanceledException) { }
            catch (Exception ex) { OnException(ex); }
            return null;
        }

        protected virtual async Task<MessageResult> ReadMessageAsync(ZBinaryReader reader) {
            try {
                do {
                    var frame = await ReadFrameHeaderAsync(reader);
                    if (frame is null)
                        return null;

                    // isClient is false when the listener created the socket
                    // so if !isClient then incoming data should be masked
                    if (!isClient && !noMaskEnabled && !frame.IsMasked) {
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

                                Monitor.AddInput(frame.TotalSize);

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

                                Monitor.AddInput(frame.TotalSize);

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
                            Monitor.AddInput(frame.TotalSize);

                            return new((Ping)frame.Payload);
                        }
                        case OpCode.Pong: {
                            if (frame.Length > 127) {
                                Disconnect(CloseStatus.MessageTooBig);
                                return null;
                            }

                            await FrameReader.ReadPayloadAsync(reader, frame, readTokenSource.Token);
                            Monitor.AddInput(frame.TotalSize);

                            return new((Pong)frame.Payload);
                        }
                        case OpCode.Close: {
                            var status = CloseStatus.NormalClosure;

                            if (frame.Length > 127) {
                                status = CloseStatus.MessageTooBig;
                                return new(new Close(status));
                            }

                            await FrameReader.ReadPayloadAsync(reader, frame, readTokenSource.Token);
                            Monitor.AddInput(frame.TotalSize);

                            if (frame.Length >= 2) {
                                using var messageReader = new ZBinaryReader(frame.Payload);
                                status = (CloseStatus)await messageReader.ReadUInt16BigEndianAsync();
                            }

                            return new(new Close(status));
                        }
                        default://don't handle any other opcodes
                            Disconnect(CloseStatus.InvalidMessageType);
                            return null;
                    }
                }
                while (true);
            }
            catch (OperationCanceledException) { }
            catch (Exception ex) { OnException(ex); }
            return null;
        }

        protected virtual async Task<Frame> ReadFrameHeaderAsync(ZBinaryReader reader) {
            try {
                do {
                    int length = 0;
                    byte[] firstTwoBytes = [0, 0];

                    do {
                        int count = await reader.ReadAsync(firstTwoBytes, length, 2 - length, readTokenSource.Token);
                        if (count == 0) {
                            Disconnect(CloseStatus.EndpointUnavailable);
                            return null;
                        }
                        length += count;
                        Monitor.AddInput(count);
                    }
                    while (length != 2);

                    if (handshake == Handshake.Initial) {
                        if (!isClient) {
                            switch (BinaryPrimitives.ReadUInt16LittleEndian(firstTwoBytes)) {
                                case 17735: // GE
                                case 17736: // HE
                                case 20304: // PO
                                    await ReadHttpRequestAsync(firstTwoBytes, reader);
                                    continue;
                                default:
                                    break;
                            }
                        }

                        if (IsWebSocket) {
                            Disconnect(CloseStatus.PolicyViolation);
                            return null;
                        }

                        // tcp
                        noMaskEnabled = true;
                    }

                    handshake = Handshake.Finished;
                    
                    return await FrameReader.ReadHeaderAsync(firstTwoBytes, reader);
                }
                while (true);
            }
            catch (OperationCanceledException) { }
            catch (Exception ex) { OnException(ex); }
            return null;
        }

        protected virtual async Task ReadHttpRequestAsync(byte[] firstTwoBytes, ZBinaryReader reader) {
            var sb = await ReadHttpHeaderAsync(firstTwoBytes, reader);
            if (sb is null) return;

            var request = HttpHelper.ParseRequestHeaders(sb.ToString());

            if (request.Method == "GET" &&
                request.Protocol.StartsWith("HTTP") &&
                request.Headers.TryGetValue("UPGRADE", out string upgrade) &&
                request.Headers.TryGetValue("CONNECTION", out string connection) &&
                upgrade.Equals("websocket", StringComparison.OrdinalIgnoreCase) &&
                connection.Equals("upgrade", StringComparison.OrdinalIgnoreCase)) {

                await ReadWebSocketUpgradeAsync(reader, request);
                return;
            }

            if (!AllowHTTPRequests) {
                await SendAsync((Raw)HttpHelper.ResponseHeaderBytes(HttpStatusCode.Forbidden));
                throw new ZorboSocketException(CloseStatus.InvalidPayloadData, "HTTP requests are not supported on this socket.");
            }

            ZBinaryReader content = null;

            if (request.Method == "POST") {
                if (request.Headers.TryGetValue("CONTENT-LENGTH", out string len)) {

                    if (!int.TryParse(len, out int length)) {
                        await SendAsync((Raw)HttpHelper.ResponseHeaderBytes(HttpStatusCode.BadRequest));
                        throw new ZorboSocketException(CloseStatus.InvalidPayloadData, "Invalid Content-length header.");
                    }

                    if (length > MaxRequestContentSize) {
                        await SendAsync((Raw)HttpHelper.ResponseHeaderBytes(HttpStatusCode.BadRequest));
                        throw new ZorboSocketException(CloseStatus.MessageTooBig, "Request Content-length exceeds MaxRequestContentSize.");
                    }

                    byte[] buffer = ArrayPool<byte>.Shared.Rent(length);
                    try {
                        content = new ZBinaryReader();
                        Memory<byte> memory = buffer.AsMemory(0, length);

                        await reader.ReadExactlyAsync(memory, readTokenSource.Token);
                        await content.BaseStream.WriteAsync(memory);

                        Monitor.AddInput(length);
                    }
                    catch { content.Dispose(); throw; }
                    finally { ArrayPool<byte>.Shared.Return(buffer); }
                }
            }

            OnHttpRequestReceived(content, request);
        }

        protected virtual async Task ReadWebSocketUpgradeAsync(ZBinaryReader reader, RequestMetadata request) {
            if (!request.Headers.TryGetValue("SEC-WEBSOCKET-KEY", out string key) ||
                !request.Headers.TryGetValue("SEC-WEBSOCKET-VERSION", out string version) || version != "13") {
                await SendAsync((Raw)HttpHelper.ResponseHeaderBytes(HttpStatusCode.BadRequest));
                throw new ZorboSocketException(CloseStatus.ProtocolError, "Invalid WebSocket upgrade request.");
            }

            try {
                sessionGuid = new Guid(Convert.FromBase64String(key));
            }
            catch { sessionGuid = Guid.Empty; }

            if (sessionGuid == Guid.Empty) {
                await SendAsync((Raw)HttpHelper.ResponseHeaderBytes(HttpStatusCode.BadRequest));
                throw new ZorboSocketException(CloseStatus.InvalidPayloadData, "Invalid WebSocket upgrade request.");
            }

            IsWebSocket = true;
            handshake = Handshake.Finished;

            Dictionary<string, string> headers = [];

            if (request.Headers.TryGetValue("ORIGIN", out string origin)) {
                headers.Add("Access-Control-Allow-Origin", origin);
                headers.Add("Access-Control-Allow-Credentials", "true");
                headers.Add("Access-Control-Allow-Headers", "content-type");
            }

            if (request.Headers.TryGetValue("SEC-WEBSOCKET-EXTENSIONS", out string ext)) {
                if (ext.Contains("no-masking", StringComparison.OrdinalIgnoreCase)) {
                    noMaskEnabled = true;
                    headers.Add("Sec-WebSocket-Extensions", "no-masking");
                }
            }

            UpdateUri();
            await SendWebSocketAccept([.. headers]);
        }

        // This is called from ConnectAsyncInternal()
        protected virtual async Task ReadWebSocketAcceptAsync() {
            using var reader = new ZBinaryReader(GetSocketStream(), true);

            var sb = await ReadHttpHeaderAsync(reader);
            if (sb is null) return;

            string headers = sb.ToString();
            Monitor.AddInput(reader.Encoding.GetByteCount(headers));

            var response = HttpHelper.ParseResponseHeaders(headers);

            if (!IsValidWebSocketAccept(response))
                throw new ZorboSocketException(CloseStatus.ProtocolError, "Invalid WebSocket upgrade response.");

            handshake = Handshake.Finished;

            if (response.Headers.TryGetValue("SEC-WEBSOCKET-EXTENSIONS", out string ext)) {
                if (ext.Contains("no-masking", StringComparison.OrdinalIgnoreCase))
                    noMaskEnabled = true;
            }
        }

        protected virtual bool IsValidWebSocketAccept(ResponseMetadata response) {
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

        protected virtual Task<StringBuilder> ReadHttpHeaderAsync(ZBinaryReader reader) {
            var sb = new StringBuilder();
            return ReadHttpHeaderAsync(sb, reader);
        }

        protected virtual Task<StringBuilder> ReadHttpHeaderAsync(byte[] firstTwoBytes, ZBinaryReader reader) {
            var sb = new StringBuilder();
            sb.Append(reader.Encoding.GetString(firstTwoBytes));
            return ReadHttpHeaderAsync(sb, reader);
        }

        protected virtual async Task<StringBuilder> ReadHttpHeaderAsync(StringBuilder sb, ZBinaryReader reader) {
            while (true) {
                sb.Append(await reader.ReadCharAsync(readTokenSource.Token));

                if (sb.Length > MaxRequestHeaderSize)
                    throw new ZorboSocketException(CloseStatus.MessageTooBig, "Request header exceeds MaxRequestHeaderSize.");

                if (sb.EndsWith("\r\n\r\n"))
                    return sb;
            }
        }

        #endregion

        #region " Event Emitters "

        protected virtual async void OnAccepted(ZorboSocket client) {
            await (Accepted?.Invoke(this, new(client)) ?? Task.CompletedTask);
        }

        // Client-side rejected (Connect failed)
        protected virtual async void OnRejected(Exception ex) { 
            await (Rejected?.Invoke(this, new(this, ex)) ?? Task.CompletedTask);
        }

        // Server-side rejected (Accept / Authenticate failed)
        protected virtual async void OnRejected(ZorboSocket client, Exception ex) {
            await client.DisposeAsync();
            await (Rejected?.Invoke(this, new(client, ex)) ?? Task.CompletedTask);
        }

        protected virtual async void OnConnected() {
            await (Connected?.Invoke(this, EventArgs.Empty) ?? Task.CompletedTask);
        }

        protected virtual async void OnMessageReceived(MessageResult result, EndPoint remoteEp) {
            await (Received?.Invoke(this, new(result.Id, result.Message, incomingMsgType, remoteEp)) ?? Task.CompletedTask);
        }

        protected virtual async void OnControlReceived(object message) {
            await (Received?.Invoke(this, new(0, message, MessageType.Binary, RemoteEndPoint)) ?? Task.CompletedTask);
        }

        protected virtual async void OnHttpRequestReceived(ZBinaryReader content, RequestMetadata request) {
            content?.Position = 0;
            await (HttpRequest?.Invoke(this, new(request, content)) ?? Task.CompletedTask);
            content?.Dispose();
        }

        protected virtual async void OnException(Exception ex, bool close = true) {
            if (close && !isClosing) {
                if (ex is ZorboSocketException zex)
                    Disconnect(zex.CloseStatus);
                else 
                    Disconnect(CloseStatus.InternalServerError);
            }
            await (Exception?.Invoke(this, new(ex)) ?? Task.CompletedTask);
        }

        protected virtual async void OnDisconnected(CloseStatus status) {
            await (Disconnected?.Invoke(this, new(status)) ?? Task.CompletedTask);
        }

        #endregion

        #region " Disconnect "

        public virtual void Disconnect() {
            Disconnect(CloseStatus.NormalClosure);
        }

        public virtual void Disconnect(CloseStatus status) {
            lock (closeLock)
                activeCloseTask ??= DisconnectAsyncInternal(status, false);
        }

        protected virtual void DisconnectRequest(CloseStatus status) {
            lock (closeLock)
                activeCloseTask ??= DisconnectAsyncInternal(status, true);
        }

        public virtual Task DisconnectAsync() {
            return DisconnectAsync(CloseStatus.NormalClosure);
        }

        public virtual Task DisconnectAsync(CloseStatus status) {
            lock (closeLock)
                return activeCloseTask ??= DisconnectAsyncInternal(status, false);
        }

        protected virtual async Task DisconnectAsyncInternal(CloseStatus status, bool peerRequested) {
            if (IsConnected &&
                handshake == Handshake.Finished &&
                status != CloseStatus.EndpointUnavailable) {

                Send(new Close(status));
                isClosing = true;
                
                if (!peerRequested) {
                    // attempt to wait for a close response
                    try {
                        var timeout = TimeSpan.FromMilliseconds(300);
                        if (isReading) {
                            // using read loop
                            await disconnectTcs.Task.WaitAsync(timeout);
                        }
                        else { // using async read
                            if (activeReadTask is not null && !activeReadTask.IsCompleted)
                                await activeReadTask.WaitAsync(timeout);

                            using var reader = new ZBinaryReader(GetSocketStream(), true);
                            await ReadMessageAsync(reader).WaitAsync(timeout);
                        }
                    }
                    catch (TimeoutException) { }
                    catch (ObjectDisposedException) { }
                }
            }
            await CloseAsync();
            OnDisconnected(status);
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
            noMaskEnabled = false;

            var timeout = TimeSpan.FromMilliseconds(300);

            if (activeWriteTask is not null && !activeWriteTask.IsCompleted)
                try { await activeWriteTask.WaitAsync(timeout); }
                catch { }

            if (acceptTokenSource is not null)
                await acceptTokenSource.CancelAsync();

            if (readTokenSource is not null)
                await readTokenSource.CancelAsync();

            if (activeReadTask is not null && !activeReadTask.IsCompleted)
                try { await activeReadTask.WaitAsync(timeout); }
                catch { }

            if (socket is not null) {
                await socket.DestroyAsync();
                socket = null;
            }

            if (sslStream is not null)
                await sslStream.DisposeAsync();
            sslStream = null;

            if (netStream is not null)
                await netStream.DisposeAsync();
            netStream = null;

            if (messageStream is not null)
                await messageStream.DisposeAsync();
            messageStream = null;

            acceptTokenSource?.Dispose();
            acceptTokenSource = null;
            activeAcceptTask = null;

            readTokenSource?.Dispose();
            readTokenSource = null;

            activeWriteTask = null;
            activeReadTask = null;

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