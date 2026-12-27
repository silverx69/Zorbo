using System.Net;
using System.Net.Security;
using System.Security.Cryptography.X509Certificates;
using Zorbo.Data;
using Zorbo.Net.Messages;

namespace Zorbo.Net
{
    public enum SocketProtocol : byte
    {
        Tcp,
        Udp
    }

    public enum OpCode : byte
    {
        Continuation,
        Text = 0x1,
        Binary = 0x2,
        Close = 0x8,
        Ping = 0x9,
        Pong = 0xA
    }

    public enum MessageType : byte
    {
        Text,
        Binary
    }

    public enum CloseStatus : ushort
    {
        NormalClosure = 1000,
        EndpointUnavailable = 1001,
        ProtocolError = 1002,
        InvalidMessageType = 1003,
        Empty = 1005,
        InvalidPayloadData = 1007,
        PolicyViolation = 1008,
        MessageTooBig = 1009,
        MandatoryExtension = 1010,
        InternalServerError = 1011
    }

    public interface IZorboSocket : IDisposable, IAsyncDisposable
    {
        Uri RemoteUri { get; }

        bool IsConnected { get; }
        bool IsListening { get; }

        bool IsWebSocket { get; }
        bool IsSecureSocket { get; }

        int BufferSize { get; }

        int FragmentSize { get; }
        int MaxMessageSize { get; }

        IMonitor Monitor { get; }
        MessageType MessageType { get; set; }
        IMessageConverter Converter { get; }
        SocketProtocol Protocol { get; }

        IPEndPoint LocalEndPoint { get; }
        IPEndPoint RemoteEndPoint { get; }

        X509Certificate Certificate { get; }
        RemoteCertificateValidationCallback CertificateCallback { get; }

        void Bind(IPEndPoint endpoint);
        void Listen(int backlog = 100);
        
        void BeginAccept();
        Task<IZorboSocket> AcceptAsync();

        void Connect(Uri uri);
        void Connect(string host, int port);
        void Connect(IPAddress ip, int port);
        void Connect(IPEndPoint endpoint);

        Task ConnectAsync(Uri uri);
        Task ConnectAsync(string host, int port);
        Task ConnectAsync(IPAddress ip, int port);
        Task ConnectAsync(IPEndPoint endpoint);

        void Send(object message);
        void Send(object message, MessageType type);
        void Send(object message, EndPoint endpoint);
        void Send(object message, EndPoint endpoint, MessageType type);

        Task SendAsync(object message);
        Task SendAsync(object message, MessageType type);
        Task SendAsync(object message, EndPoint endpoint);
        Task SendAsync(object message, EndPoint endpoint, MessageType type);

        void BeginReceive();
        Task<MessageResult> ReceiveAsync();

        void Disconnect();
        void Disconnect(CloseStatus status);

        Task DisconnectAsync();
        Task DisconnectAsync(CloseStatus status);

        void Close();
        Task CloseAsync();

        event SocketEventHandler<AcceptEventArgs> Accepted;
        event SocketEventHandler<RejectedEventArgs> Rejected;
        event SocketEventHandler<EventArgs> Connected;
        event SocketEventHandler<ReceivedEventArgs> Received;
        event SocketEventHandler<HttpRequestEventArgs> HttpRequest;
        event SocketEventHandler<ExceptionEventArgs> Exception;
        event SocketEventHandler<DisconnectEventArgs> Disconnected;
    }

    public class AcceptEventArgs(IZorboSocket socket) : EventArgs
    {
        public IZorboSocket Socket { get; private set; } = socket;
    }

    public class RejectedEventArgs(IZorboSocket socket, Exception ex) : EventArgs
    {
        public IZorboSocket Socket { get; private set; } = socket;

        public Exception Exception { get; private set; } = ex;
    }

    public class ReceivedEventArgs : EventArgs
    {
        public ushort Id { get; private set; }

        public object Message { get; private set; }

        public MessageType MessageType { get; private set; }

        public EndPoint RemoteEndPoint { get; private set; }

        public ReceivedEventArgs(ushort id, object message, MessageType msgType) 
            : this(id, message, msgType, null) { }

        public ReceivedEventArgs(ushort id, object message, MessageType msgType, EndPoint remoteEp) {
            Id = id;
            Message = message;
            MessageType = msgType;
            RemoteEndPoint = remoteEp;
        }

        /// <summary>
        /// Simple helper method to cast the Message object to the specified type.
        /// </summary>
        /// <exception cref="InvalidCastException"></exception>
        public T MessageAs<T>() { return (T)Message; }
    }

    public class HttpRequestEventArgs : EventArgs
    {
        readonly RequestMetadata request;
        readonly ZBinaryReader content;

        public string Method { get { return request.Method; } }

        public string Resource { get { return request.Resource; } }

        public string Protocol { get { return request.Protocol; } }

        public Dictionary<string, string> Headers { get { return request.Headers; } }

        public ZBinaryReader Content { get { return content; } }

        public HttpRequestEventArgs(RequestMetadata request, ZBinaryReader content) {
            this.request = request;
            this.content = content;
        }
    }

    public class ExceptionEventArgs : EventArgs
    {
        public Exception Exception { get; private set; }

        public EndPoint RemoteEndPoint { get; private set; }

        public ExceptionEventArgs(Exception ex) {
            Exception = ex;
        }

        public ExceptionEventArgs(Exception ex, IPEndPoint remoteEp)
            : this(ex) {
            RemoteEndPoint = remoteEp;
        }
    }

    public class DisconnectEventArgs(CloseStatus status) : EventArgs
    {
        public CloseStatus Status { get; private set; } = status;
    }

    public delegate Task SocketEventHandler<T>(IZorboSocket sender, T e) where T : EventArgs;
}
