using System.Buffers.Binary;
using System.ComponentModel.DataAnnotations;
using System.Net;
using System.Security.Cryptography;
using Zorbo.Chat.Messages;
using Zorbo.Net;
using Zorbo.Net.Messages;

namespace Zorbo.Chat.Server
{
    public class ChatClient : IDisposable, IAsyncDisposable
    {
        public bool IsLocalHost {
            get;
            internal set;
        }

        public IZorboSocket Socket {
            get;
            private set;
        }

        public MessageType MessageType {
            get { return Socket?.MessageType ?? MessageType.Binary; }
        }

        public Database.Profile Profile {
            get;
            internal set;
        }

        public Database.Channel Channel {
            get;
            internal set;
        }

        public IPEndPoint LocalEndPoint {
            get { return Socket?.LocalEndPoint; }
        }

        public IPEndPoint RemoteEndPoint {
            get { return Socket?.RemoteEndPoint; }
        }

        public DateTime LastUpdate {
            get;
            internal set;
        }

        public DateTime LastHeartbeat {
            get;
            internal set;
        }

        internal UploadStream Upload {
            get;
            private set;
        }

        internal class UploadStream : IDisposable, IAsyncDisposable
        {
            MemoryStream stream;

            public bool IsComplete {
                get {
                    if (stream is null) return true;
                    return stream.Length >= FileSize;
                }
            }

            public bool IsExpired {
                get { return DateTime.Now.Subtract(LastWrite).TotalMinutes >= 1d; }
            }

            public Guid Token { get; private set; }

            public string MimeType { get; private set; }

            public long FileSize { get; private set; }

            public string FileHash { get; private set; }

            public DateTime LastWrite { get; private set; }

            internal UploadStream(ClientShareStart share) {
                ArgumentNullException.ThrowIfNull(share, nameof(share));
                Token = share.Token;
                MimeType = share.MimeType;
                FileSize = share.FileSize;
                FileHash = share.FileHash;
                stream = new MemoryStream();
                LastWrite = DateTime.Now;
            }

            public Task WriteAsync(byte[] buffer, int index, int count) {
                return WriteAsync(buffer.AsMemory(index, count));
            }

            public async Task WriteAsync(ReadOnlyMemory<byte> memory) {
                LastWrite = DateTime.Now;
                await stream.WriteAsync(memory);
            }

            public async Task<string> HashAsync() {
                stream.Position = 0;
                return Convert.ToBase64String(await SHA256.HashDataAsync(stream));
            }

            public async Task CopyToAsync(Stream output) {
                stream.Position = 0;
                await stream.CopyToAsync(output);
            }

            public void Dispose() {
                stream?.Dispose();
                stream = null;
                GC.SuppressFinalize(this);
            }

            public async ValueTask DisposeAsync() {
                if (stream is not null) {
                    await stream.DisposeAsync();
                    stream = null;
                }
                GC.SuppressFinalize(this);
            }
        }

        public ChatClient(IZorboSocket socket, MessageType messageType) {
            ArgumentNullException.ThrowIfNull(socket, nameof(socket));
            Socket = socket;
            Socket.Received += OnReceived;
            Socket.Exception += OnException;
            Socket.Disconnected += OnDisconnected;
            Socket.MessageType = messageType;
            LastUpdate = LastHeartbeat = DateTime.Now;
        }


        public async Task CreateUpload(ClientShareStart share) {
            if (Upload is not null)
                await Upload.DisposeAsync();
            Upload = new UploadStream(share);
        }

        public void DisposeUpload() {
            Upload?.Dispose();
            Upload = null;
        }

        public async Task DisposeUploadAsync() {
            if (Upload is not null) {
                await Upload.DisposeAsync();
                Upload = null;
            }
        }

        public void Send(object message) {
            if (MessageValidator.Validate(message, out var results))
                Socket.Send(message);
            else
                // if we're sending an invalid message, throw an exception
                throw new ValidationException(results[0].ErrorMessage);
        }

        public async Task SendAsync(object message) {
            if (MessageValidator.Validate(message, out var results))
                await Socket.SendAsync(message);
            else
                // if we're sending an invalid message, throw an exception
                throw new ValidationException(results[0].ErrorMessage);
        }

        internal void SendHearbeat(DateTime time) {
            byte[] tmp = new byte[sizeof(long)];
            BinaryPrimitives.WriteInt64LittleEndian(tmp, time.Ticks);
            // skip validation
            Socket.Send(new Ping(tmp));
        }

        internal async Task SendHearbeatAsync(DateTime time) {
            byte[] tmp = new byte[sizeof(long)];
            BinaryPrimitives.WriteInt64LittleEndian(tmp, time.Ticks);
            // skip validation
            await Socket.SendAsync(new Ping(tmp));
        }

        protected virtual Task OnReceived(IZorboSocket sender, ReceivedEventArgs e) {
            Socket.MessageType = e.MessageType;

            if (!MessageValidator.Validate(e.Message, out var results)) {
                Send(new ServerError(results[0].ErrorMessage));
                Disconnect(CloseStatus.InvalidPayloadData);
                return Task.CompletedTask;
            }

            return Received?.Invoke(this, new(e)) ?? Task.CompletedTask;
        }

        protected virtual Task OnException(IZorboSocket sender, ExceptionEventArgs e) {
            return Exception?.Invoke(this, e) ?? Task.CompletedTask;
        }

        protected virtual Task OnDisconnected(IZorboSocket sender, DisconnectEventArgs e) {
            return Disconnected?.Invoke(this, e) ?? Task.CompletedTask;
        }

        public void Disconnect(CloseStatus status = CloseStatus.NormalClosure) {
            Socket.Disconnect(status);
        }

        public async Task DisconnectAsync(CloseStatus status = CloseStatus.NormalClosure) {
            await Socket.DisconnectAsync(status);
        }

        public void Dispose() {
            ClearEvents();
            Socket?.Dispose();
            Socket = null;
            Upload?.Dispose();
            Upload = null;
            GC.SuppressFinalize(this);
        }

        public async ValueTask DisposeAsync() {
            ClearEvents();
            if (Socket is not null) {
                await Socket.DisposeAsync();
                Socket = null;
            }
            if (Upload is not null) {
                await Upload.DisposeAsync();
                Upload = null;
            }
            GC.SuppressFinalize(this);
        }

        private void ClearEvents() {
            Received = null;
            Exception = null;
            Disconnected = null;
        }

        public event ClientEventHandler<ClientReceivedEventArgs> Received;
        public event ClientEventHandler<ExceptionEventArgs> Exception;
        public event ClientEventHandler<DisconnectEventArgs> Disconnected;
    }

    public delegate Task ClientEventHandler<T>(ChatClient sender, T e) where T : EventArgs;
}