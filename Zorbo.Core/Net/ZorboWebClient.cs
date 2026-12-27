using System.Buffers;
using System.Net;
using System.Net.Security;
using System.Net.WebSockets;
using System.Security.Cryptography.X509Certificates;
using Zorbo.Data;
using Zorbo.Net.Messages;

namespace Zorbo.Net
{
    public class ZorboWebClient : IZorboSocket
    {
        ClientWebSocket socket;

        volatile bool isReading;
        volatile bool isWriting;
        volatile bool isClosing;

        MemoryStream messageStream;
        Queue<QueuedMessage> writeQueue;

        Task activeOpenTask;
        Task activeCloseTask;
        Task activeReadTask;
        Task activeWriteTask;

        readonly Lock openLock = new();
        readonly Lock closeLock = new();
        readonly Lock readLock = new();
        readonly Lock writeLock = new();

        CancellationTokenSource readTokenSource;
        
        public Uri RemoteUri {
            get; 
            protected set;
        }

        public bool IsConnected {
            get { return !isClosing && socket is not null && socket.State == WebSocketState.Open; }
        }


        public bool IsWebSocket => true;

        public bool IsSecureSocket { get; set; }


        public IMonitor Monitor { get; protected set; }

        public MessageType MessageType { get; set; } = MessageType.Binary;

        public IMessageConverter Converter { get; protected set; }

        public SocketProtocol Protocol => SocketProtocol.Tcp;


        public int BufferSize { get; set; } = 16384; //16KB

        /// <summary>
        /// The approximate size, in bytes, of a message before it should be fragmented into multiple frames.
        /// </summary>
        public int FragmentSize { get; set; } = 32768; //32KB

        /// <summary>
        /// The maximum size, in bytes, of any message (the combined size of all frames). 
        /// </summary>
        public int MaxMessageSize { get; set; } = 10485760; //10MB


        // * Not supported 
        bool IZorboSocket.IsListening => false;

        IPEndPoint IZorboSocket.LocalEndPoint => null;

        IPEndPoint IZorboSocket.RemoteEndPoint => null;

        X509Certificate IZorboSocket.Certificate => null;

        RemoteCertificateValidationCallback IZorboSocket.CertificateCallback => null;
        // *

        protected class QueuedMessage(object msg, MessageType type)
        {
            public object Message { get; set; } = msg;
            public MessageType Type { get; set; } = type;
        }


        public ZorboWebClient() 
            : this(new MessageConverter()) { }

        public ZorboWebClient(IMessageConverter converter) {
            ArgumentNullException.ThrowIfNull(converter, nameof(converter));
            Converter = converter;
            Monitor = new IOMonitor();
            CreateSocket();
        }

        protected virtual void CreateSocket() {
            isClosing = false;
            activeOpenTask = null;
            activeCloseTask = null;
            socket ??= new ClientWebSocket();
            writeQueue ??= [];
            readTokenSource ??= new CancellationTokenSource();
            messageStream ??= new MemoryStream();
        }

        public virtual void Connect(Uri uri) {
            RemoteUri = uri;
            switch (uri.Scheme) {
                case "ws":
                    break;
                case "wss":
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
            ArgumentException.ThrowIfNullOrWhiteSpace(host, nameof(host));

            EndPoint endpoint = IPAddress.TryParse(host, out var ip) ?
                new IPEndPoint(ip, port) :
                new DnsEndPoint(host, port);

            UpdateUri(endpoint);
            Connect(endpoint);
        }

        public virtual void Connect(IPAddress ip, int port) {
            ArgumentNullException.ThrowIfNull(ip, nameof(ip));
            Connect(new IPEndPoint(ip, port));
        }

        public virtual void Connect(IPEndPoint endpoint) {
            UpdateUri(endpoint);
            Connect((EndPoint)endpoint);
        }

        protected virtual void Connect(EndPoint endpoint) {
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
                case "ws":
                    break;
                case "wss":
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
            lock (openLock) {
                if (activeOpenTask is not null && !activeOpenTask.IsCompleted)
                    throw new InvalidOperationException("A connection operation is already in progress.");
                return activeOpenTask = ConnectAsyncInternal(endpoint, false);
            }
        }

        protected virtual async Task ConnectAsyncInternal(EndPoint endpoint, bool @event) {
            CreateSocket();

            using var cts = new CancellationTokenSource(TimeSpan.FromMinutes(1L));
            
            try {
                await socket.ConnectAsync(RemoteUri, cts.Token);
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

        #region " Send "

        public virtual void Send(object msg) {
            Send(msg, MessageType);
        }

        public virtual void Send(object msg, MessageType type) {
            Send(msg, null, type);
        }

        public virtual void Send(object msg, EndPoint endpoint) {
            Send(msg, endpoint, MessageType);
        }

        public virtual void Send(object msg, EndPoint endpoint, MessageType type) {
            lock (writeLock) {
                if (isWriting) {
                    writeQueue.Enqueue(new QueuedMessage(msg, type));
                    return;
                }
                isWriting = true;
                activeWriteTask = SendAsyncInternal(msg, type);
            }
        }

        public virtual Task SendAsync(object msg) {
            return SendAsync(msg, MessageType);
        }

        public virtual Task SendAsync(object msg, MessageType type) {
            return SendAsync(msg, null, type);
        }

        public virtual Task SendAsync(object msg, EndPoint endpoint) {
            return SendAsync(msg, endpoint, MessageType);
        }

        public virtual Task SendAsync(object msg, EndPoint endpoint, MessageType type) {
            lock (writeLock) {
                if (isWriting) {
                    writeQueue.Enqueue(new QueuedMessage(msg, type));
                    return activeWriteTask;
                }
                isWriting = true;
                return activeWriteTask = SendAsyncInternal(msg, type);
            }
        }

        protected virtual async Task SendAsyncInternal(object msg, MessageType type) {
            try {
                do {
                    await Write(msg, type);

                    lock (writeLock) {
                        if (writeQueue is null || !writeQueue.TryDequeue(out var queued)) {
                            isWriting = false;
                            return;
                        }
                        msg = queued.Message;
                        type = queued.Type;
                    }
                }
                while (isWriting);
            }
            catch (Exception ex) { await OnException(ex); }
        }

        protected virtual async Task Write(object msg, MessageType type) {
            using var writer = new ZBinaryWriter();
            try {
                if (msg is Raw raw)
                    await socket.SendAsync(raw.Data.AsMemory(raw.Index, raw.Count), (WebSocketMessageType)type, true, default);
                else {
                    await Converter.WriteAsync(writer, msg, type);
                    await WriteFrame(writer, type);
                }
            }
            catch (Exception ex) { await OnException(ex); }
        }

        protected virtual async Task WriteFrame(ZBinaryWriter writer, MessageType type) {
            writer.Position = 0;
            byte[] buffer = ArrayPool<byte>.Shared.Rent(FragmentSize);
            try {
                while (writer.Remaining > FragmentSize) {
                    await writer.BaseStream.ReadExactlyAsync(buffer);
                    await socket.SendAsync(buffer, (WebSocketMessageType)type, (writer.Remaining == 0), default);
                }

                if (writer.Remaining > 0) {
                    await writer.BaseStream.ReadExactlyAsync(buffer.AsMemory(0, (int)writer.Remaining));
                    await socket.SendAsync(buffer, (WebSocketMessageType)type, true, default);
                }
            }
            catch (Exception ex) { await OnException(ex); }
            finally { ArrayPool<byte>.Shared.Return(buffer); }
        }

        #endregion

        public virtual void BeginReceive() {
            lock (readLock) {
                if (isReading)
                    throw new InvalidOperationException("Receive loop already initiated.");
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

                if (activeReadTask is null || activeReadTask.IsCompleted)
                    newTask = ReceiveAsyncInternal();
                else
                    newTask = activeReadTask
                        .ContinueWith((t) => ReceiveAsyncInternal(), TaskScheduler.Default)
                        .Unwrap();

                activeReadTask = newTask;
                return newTask;
            }
        }

        protected virtual async Task<MessageResult> ReceiveAsyncInternal() {
            byte[] buffer = ArrayPool<byte>.Shared.Rent(BufferSize);
            try {
                do {
                    var result = await socket.ReceiveAsync(buffer, readTokenSource.Token);

                    if (result.MessageType == WebSocketMessageType.Close) {
                        Disconnect((CloseStatus)(result.CloseStatus ?? WebSocketCloseStatus.NormalClosure));
                        return null;
                    }

                    if (result.Count == 0) { // ?
                        Disconnect(CloseStatus.EndpointUnavailable);
                        return null;
                    }

                    if (result.Count + messageStream.Length > MaxMessageSize) {
                        Disconnect(CloseStatus.MessageTooBig);
                        return null;
                    }

                    await messageStream.WriteAsync(buffer.AsMemory(0, result.Count));

                    if (result.EndOfMessage) {
                        var msgType = (MessageType)result.MessageType;

                        messageStream.Position = 0;
                        using var reader = new ZBinaryReader(messageStream, true);

                        var message = await Converter.ReadAsync(reader, msgType);

                        await OnMessageReceived(message, msgType);

                        messageStream.SetLength(0);
                        return message;
                    }
                }
                while (IsConnected);
            }
            catch (OperationCanceledException) { }
            catch (Exception ex) { await OnException(ex); }
            finally { ArrayPool<byte>.Shared.Return(buffer); }
            return null;
        }

        protected virtual void UpdateUri(EndPoint endpoint = null) {
            if (IsSecureSocket)
                RemoteUri = endpoint.ToUri("wss");
            else
                RemoteUri = endpoint.ToUri("ws");
        }

        protected virtual async Task OnConnected() {
            await (Connected?.Invoke(this, EventArgs.Empty) ?? Task.CompletedTask);
        }

        protected virtual async Task OnRejected(Exception ex) { 
            await (Rejected?.Invoke(this, new(this, ex)) ?? Task.CompletedTask);
        }

        protected virtual async Task OnMessageReceived(MessageResult result, MessageType type) {
            await (Received?.Invoke(this, new(result.Id, result.Message, type, null)) ?? Task.CompletedTask);
        }

        protected virtual Task OnException(Exception ex, CloseStatus closeStatus) {
            return OnException(ex, true, closeStatus);
        }

        protected virtual async Task OnException(Exception ex, bool disconnect = true, CloseStatus closeStatus = CloseStatus.InternalServerError) {
            if (disconnect && !isClosing) Disconnect(closeStatus);
            await (Exception?.Invoke(this, new(ex)) ?? Task.CompletedTask);
        }

        protected virtual async Task OnDisconnected(CloseStatus status) {
            await (Disconnected?.Invoke(this, new(status)) ?? Task.CompletedTask);
        }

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
            if (IsConnected) {
                isClosing = true;
                try {
                    await socket.CloseAsync((WebSocketCloseStatus)status, null, default);
                }
                catch (WebSocketException) when (socket.State == WebSocketState.Aborted) { }
                catch (Exception ex) {
                    await OnException(ex, false);
                }
            }
            isClosing = true;
            await CloseAsync();
            await OnDisconnected(status);
        }

        public virtual void Close() {
            CloseAsync().Wait();
        }

        public virtual async Task CloseAsync() {
            isReading = false;

            if (activeWriteTask is not null && !activeWriteTask.IsCompleted)
                await activeWriteTask;

            if (readTokenSource is not null)
                await readTokenSource.CancelAsync();

            if (activeReadTask is not null && !activeReadTask.IsCompleted)
                try {
                    await activeReadTask.WaitAsync(TimeSpan.FromMilliseconds(300));
                }
                catch (TimeoutException) { }

            socket?.Dispose();
            socket = null;

            if (messageStream is not null) {
                await messageStream.DisposeAsync();
                messageStream = null;
            }

            readTokenSource?.Dispose();
            readTokenSource = null;

            activeWriteTask = null;
            activeReadTask = null;

            Monitor.Reset();

            lock (writeLock) {
                isWriting = false;
                writeQueue?.Clear();
                writeQueue = null;
            }
        }

        public void Dispose() {
            ClearEvents();
            Close();
            GC.SuppressFinalize(this);
        }

        public async ValueTask DisposeAsync() {
            ClearEvents();
            await CloseAsync();
            GC.SuppressFinalize(this);
        }

        private void ClearEvents() {
            Rejected = null;
            Connected = null;
            Received = null;
            Exception = null;
            Disconnected = null;
        }


        void IZorboSocket.Bind(IPEndPoint endpoint) {
            throw new PlatformNotSupportedException();
        }

        void IZorboSocket.Listen(int backlog) {
            throw new PlatformNotSupportedException();
        }

        void IZorboSocket.BeginAccept() {
            throw new PlatformNotSupportedException();
        }

        Task<IZorboSocket> IZorboSocket.AcceptAsync() {
            throw new PlatformNotSupportedException();
        }

        event SocketEventHandler<AcceptEventArgs> IZorboSocket.Accepted {
            add { throw new PlatformNotSupportedException(); }
            remove { throw new PlatformNotSupportedException(); }
        }

        event SocketEventHandler<HttpRequestEventArgs> IZorboSocket.HttpRequest {
            add { throw new PlatformNotSupportedException(); }
            remove { throw new PlatformNotSupportedException(); }
        }

        public event SocketEventHandler<EventArgs> Connected;
        public event SocketEventHandler<RejectedEventArgs> Rejected;
        public event SocketEventHandler<ReceivedEventArgs> Received;
        public event SocketEventHandler<ExceptionEventArgs> Exception;
        public event SocketEventHandler<DisconnectEventArgs> Disconnected;
    }
}
