using System.ComponentModel.DataAnnotations;
using System.Net;
using System.Net.Security;
using Zorbo.Chat.Messages;
using Zorbo.Net;
using Zorbo.Net.Messages;

namespace Zorbo.Chat.Client
{
    public class ChatClient : Observable, IDisposable, IAsyncDisposable
    {
        public IZorboSocket Socket {
            get;
            private set;
        }

        public bool IsConnected {
            get { return Socket?.IsConnected ?? false; }
        }

        public bool IsSecureSocket {
            get { return Socket?.IsSecureSocket ?? false; }
        }

        public MessageType MessageType { get; set; } = MessageType.Binary;

        public RemoteCertificateValidationCallback CertificateCallback { 
            get;
            set;
        }

        public void Connect(Uri uri) {
            CreateSocket();
            Socket.Connect(uri);
        }

        public void Connect(string host, int port) {
            CreateSocket();
            Socket.Connect(host, port);
        }

        public void Connect(IPAddress ip, int port) {
            CreateSocket();
            Socket.Connect(ip, port);
        }

        public void Connect(IPEndPoint endpoint) {
            CreateSocket();
            Socket.Connect(endpoint);
        }

        public Task ConnectAsync(Uri uri) {
            CreateSocket();
            return Socket.ConnectAsync(uri);
        }

        public Task ConnectAsync(string host, int port) {
            CreateSocket();
            return Socket.ConnectAsync(host, port);
        }

        public Task ConnectAsync(IPAddress ip, int port) {
            CreateSocket();
            return Socket.ConnectAsync(ip, port);
        }

        public Task ConnectAsync(IPEndPoint endpoint) {
            CreateSocket();
            return Socket.ConnectAsync(endpoint);
        }

        public void CreateSocket() {
            if (Socket is null) {
                if (OperatingSystem.IsBrowser())
                    Socket = new ZorboWebClient() {
                        IsSecureSocket = true
                    };
                else
                    Socket = new ZorboSocket() {
                        IsSecureSocket = true,
                        CertificateCallback = CertificateCallback
                    };
                Socket.MessageType = MessageType;
                Socket.Connected += OnConnected;
                Socket.Rejected += OnRejected;
                Socket.Received += OnReceived;
                Socket.Exception += OnException;
                Socket.Disconnected += OnDisconnected;
                OnPropertyChanged(nameof(Socket));
            }
        }

        public void Send(object message) {
            Send(message, MessageType);
        }

        public void Send(object message, MessageType type) {
            if (MessageValidator.Validate(message, out var results))
                Socket.Send(message, type);
            else
                // if we're sending an invalid message, throw an exception
                throw new ValidationException(results[0].ErrorMessage);
        }

        public Task SendAsync(object message) {
            return SendAsync(message, MessageType);
        }

        public Task SendAsync(object message, MessageType type) {
            if (MessageValidator.Validate(message, out var results))
                return Socket.SendAsync(message, type);
            else
                // if we're sending an invalid message, throw an exception
                throw new ValidationException(results[0].ErrorMessage);
        }

        protected void Receive() {
            Socket.BeginReceive();
        }

        protected Task OnConnected(IZorboSocket sender, EventArgs e) {
            Receive();
            OnPropertyChanged(nameof(IsConnected));
            return Connected?.Invoke(this, e) ?? Task.CompletedTask;
        }

        protected Task OnRejected(IZorboSocket sender, RejectedEventArgs e) {
            return Rejected?.Invoke(this, e) ?? Task.CompletedTask;
        }

        protected Task OnReceived(IZorboSocket sender, ReceivedEventArgs e) {
            if (!MessageValidator.Validate(e.Message, out var results)) {
                Disconnect(CloseStatus.InvalidPayloadData);
                return OnException(new ValidationException(results[0].ErrorMessage));
            }
            return Received?.Invoke(this, new(e)) ?? Task.CompletedTask;
        }

        protected Task OnException(Exception ex) {
            return Exception?.Invoke(this, new(ex)) ?? Task.CompletedTask;
        }

        protected Task OnException(IZorboSocket sender, ExceptionEventArgs e) {
            return Exception?.Invoke(this, e) ?? Task.CompletedTask;
        }

        protected Task OnDisconnected(IZorboSocket sender, DisconnectEventArgs e) {
            OnPropertyChanged(nameof(IsConnected));
            return Disconnected?.Invoke(this, e) ?? Task.CompletedTask;
        }

        public void Disconnect(CloseStatus status = CloseStatus.NormalClosure) {
            Socket.Disconnect(status);
        }

        public Task DisconnectAsync(CloseStatus status = CloseStatus.NormalClosure) {
            return Socket.DisconnectAsync(status);
        }

        public void Dispose() {
            ClearEvents();
            Socket?.Dispose();
            Socket = null;
            GC.SuppressFinalize(this);
        }

        public async ValueTask DisposeAsync() {
            ClearEvents();
            if (Socket is not null) {
                await Socket.DisposeAsync();
                Socket = null;
            }
            GC.SuppressFinalize(this);
        }

        private void ClearEvents() {
            Connected = null;
            Rejected = null;
            Received = null;
            Exception = null;
            Disconnected = null;
        }

        public event ClientEventHandler<EventArgs> Connected;
        public event ClientEventHandler<RejectedEventArgs> Rejected;
        public event ClientEventHandler<ClientReceivedEventArgs> Received;
        public event ClientEventHandler<ExceptionEventArgs> Exception;
        public event ClientEventHandler<DisconnectEventArgs> Disconnected;
    }

    public delegate Task ClientEventHandler<T>(ChatClient sender, T e) where T : EventArgs;
}