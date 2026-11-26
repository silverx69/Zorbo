using Microsoft.AspNetCore.Components.Forms;
using System.Buffers;
using System.Security.Cryptography;
using Zorbo.Chat.Client;
using Zorbo.Chat.Messages;
using Zorbo.Collections;
using Zorbo.Net;

namespace Zorbo.UI.Client.Shared.Services
{
    public class ZorboChat : Observable, IDisposable, IAsyncDisposable
    {
        double latency = 0d;

        ChatClient client = null;
        ServerDetails server = null;
        ClientProfile profile = null;

        Guid shareToken;
        IBrowserFile shareFile;
        ZorboPrivate activePrivate = null;

        readonly ZorboApp ZorboApp;

        readonly ObservableList<ZorboUser> users;
        readonly ReadOnlyObservableList<ZorboUser> usersRO;

        readonly ObservableList<ZorboPrivate> pvtChats;
        readonly ReadOnlyObservableList<ZorboPrivate> pvtChatsRO;

        public bool IsConnected {
            get { return client?.IsConnected ?? false; }
        }

        public double Latency {
            get { return latency; }
            private set {
                latency = value;
                OnPropertyChanged();
            }
        }

        public ServerDetails Server {
            get { return server; }
            set { SetProperty(ref server, value); }
        }

        public ClientProfile Profile {
            get { return profile; }
            set { SetProperty(ref profile, value); }
        }

        public ReadOnlyObservableList<ZorboUser> Users {
            get { return usersRO; }
        }

        public IEnumerable<ZorboUser> UsersWriting {
            get { 
                foreach(var user in users)
                    if (user.IsWriting) yield return user;
            }
        }

        public ZorboUser MyUser {
            get { return Users.FirstOrDefault(s => s.IsSelf); }
        }

        public ZorboPrivate ActivePrivate {
            get { return activePrivate; }
            set { SetProperty(ref activePrivate, value); }
        }

        public ReadOnlyObservableList<ZorboPrivate> PrivateChats {
            get { return pvtChatsRO; }
        }

        public ZorboChat(ZorboApp app, ServerDetails server) {
            ArgumentNullException.ThrowIfNull(app, nameof(app));
            ArgumentNullException.ThrowIfNull(server, nameof(server));
            ZorboApp = app;
            this.users = [];
            this.usersRO = new(users);
            this.pvtChats = [];
            this.pvtChatsRO = new(pvtChats);
            this.server = server;
        }

        public async void Connect() {
            if (client is null) {
                client = new ChatClient();
                client.Connected += OnConnected;
                client.Rejected += OnRejected;
                client.Received += OnReceived;
                client.Exception += OnException;
                client.Disconnected += OnDisconnected;
                // has no effect in a browser
                //client.CertificateCallback = Certificates.SelfSignedValidationCallback;
            }
            await OnConnecting();
            client.Connect(Server.HostName, Server.HostPort);
        }

        public async Task ConnectAsync() {
            if (client is null) {
                client = new ChatClient();
                client.Connected += OnConnected;
                client.Rejected += OnRejected;
                client.Received += OnReceived;
                client.Exception += OnException;
                client.Disconnected += OnDisconnected;
                // has no effect in a browser
                //client.CertificateCallback = Certificates.SelfSignedValidationCallback;
            }
            await OnConnecting();
            await client.ConnectAsync(Server.HostName, Server.HostPort);
        }

        public async void Reconnect() {
            await ReconnectAsync();
        }

        public async Task ReconnectAsync() {
            if (IsConnected)
                await client.DisconnectAsync();
            Connect();
        }

        public void Send(object message) {
            Send(message, client.MessageType);
        }

        public void Send(object message, MessageType type) {
            if (client.IsConnected) 
                client.Send(message, type);
        }

        public Task SendAsync(object message) {
            return SendAsync(message, client.MessageType);
        }

        public Task SendAsync(object message, MessageType type) {
            if (client.IsConnected)
                return client.SendAsync(message, type);
            return Task.CompletedTask;
        }

        public ZorboPrivate OpenPrivate(ZorboUser user) {
            var ret = PrivateChats.FirstOrDefault(s => s.User == user);
            if (ret is null)
                pvtChats.Add(ret = new ZorboPrivate(this, user));
            ActivePrivate = ret;
            return ret;
        }

        // courtesy event for the UI to utilize
        private Task OnConnecting() {
            return Connecting?.Invoke(this, EventArgs.Empty) ?? Task.CompletedTask;
        }

        private Task OnConnected(ChatClient sender, EventArgs e) {
            sender.Send(ZorboApp.Settings.Profile);
            return Connected?.Invoke(this, e) ?? Task.CompletedTask;
        }

        private Task OnRejected(ChatClient sender, RejectedEventArgs e) {
            return Rejected?.Invoke(this, e) ?? Task.CompletedTask;
        }

        private Task OnReceived(ChatClient sender, ClientReceivedEventArgs e) {
            switch (e.MessageId) {
                case MessageId.SERVER_LOGIN_ACK:
                    return OnServerLogin(e.MessageAs<ServerLoginAck>());
                case MessageId.SERVER_PROFILE:
                    return OnServerProfile(e.MessageAs<ServerProfile>());
                case MessageId.SERVER_USERLIST:
                    return OnServerUserlist(e.MessageAs<ServerUserlist>());
                case MessageId.SERVER_JOINED:
                    return OnServerJoined(e.MessageAs<ServerJoined>());
                case MessageId.SERVER_PARTED:
                    return OnServerParted(e.MessageAs<ServerParted>());
                case MessageId.SERVER_PUBLIC:
                    return OnServerPublic(e.MessageAs<ServerPublic>());
                case MessageId.SERVER_PRIVATE:
                    return OnServerPrivate(e.MessageAs<ServerPrivate>());
                case MessageId.SERVER_WRITING:
                    return OnServerWriting(e.MessageAs<ServerWriting>());
                case MessageId.SERVER_SHARE_ACCEPT:
                    return OnShareAccepted(e.MessageAs<ServerShareAccept>());
                case MessageId.SERVER_SHARE_FILE:
                    return OnServerShare(e.MessageAs<ServerShareFile>());
                case MessageId.SERVER_PING:
                    return OnClientPing(e.MessageAs<ClientPing>());
            }
            return Task.CompletedTask;
        }

        private Task OnServerLogin(ServerLoginAck e) {
            if (Profile is not null)
                Profile.CopyFrom(e);
            else
                Profile = new(e);
            return Task.CompletedTask;
        }

        private Task OnServerProfile(ServerProfile e) {
            Server.Profile.CopyFrom(e);
            return ServerProfile?.Invoke(this, EventArgs.Empty) ?? Task.CompletedTask;
        }

        private Task OnServerUserlist(ServerUserlist e) {
            users.Clear();
            users.AddRange(e.Users.Select(s => new ZorboUser(s, s.Guid.Equals(Profile.Guid))));
            OnPropertyChanged(nameof(Users));
            return Task.CompletedTask;
        }

        private Task OnServerJoined(ServerJoined e) {
            var user = users.Find(s => s.Guid.Equals(e.Guid));
            if (user is not null)
                user.CopyFrom(e);
            else {
                users.Add(user = new(e));
                OnPropertyChanged(nameof(Users));
            }
            return UserJoined?.Invoke(this, new(user)) ?? Task.CompletedTask;
        }

        private Task OnServerParted(ServerParted e) {
            var user = users.Find(s => s.Guid.Equals(e.Guid));
            if (user is null) return Task.CompletedTask;

            users.Remove(user);
            
            OnPropertyChanged(nameof(Users));
            if (user.IsWriting)
                OnPropertyChanged(nameof(UsersWriting));

            return UserParted?.Invoke(this, new(user)) ?? Task.CompletedTask;
        }

        private Task OnServerPublic(ServerPublic e) {
            var user = users.Find(s => s.Guid.Equals(e.Sender));
            if (user is null) 
                return Task.CompletedTask;
            return PublicMessage?.Invoke(this, new(user, e.Message)) ?? Task.CompletedTask;
        }

        private Task OnServerPrivate(ServerPrivate e) {
            var user = users.Find(s => s.Guid.Equals(e.Sender));
            if (user is null) 
                return Task.CompletedTask;
            return OpenPrivate(user).OnReceived(e.Message) ?? Task.CompletedTask;
        }

        private Task OnServerWriting(ServerWriting e) {
            var user = users.Find(s => s.Guid.Equals(e.Sender));
            if (user is null) return Task.CompletedTask;

            if (user.IsWriting != e.IsWriting) {
                user.IsWriting = e.IsWriting;
                user.WriteTime = DateTime.Now;
                OnPropertyChanged(nameof(UsersWriting));
            }

            return Task.CompletedTask;
        }

        private Task OnClientPing(ClientPing ping) {
            Latency = DateTime.Now.Subtract(ping.Timestamp).TotalMilliseconds;
            return Task.CompletedTask;
        }

        #region " File Sharing "

        public async Task ShareFileAsync(IBrowserFile file) {
            shareFile = file;
            shareToken = Guid.NewGuid();

            using var stream = file.OpenReadStream(10L * 1024L * 1024L);

            Send(new ClientShareStart() {
                Token = shareToken,
                MimeType = file.ContentType,
                FileSize = file.Size,
                FileHash = Convert.ToBase64String(await SHA256.HashDataAsync(stream))
            });
        }

        private async Task OnShareAccepted(ServerShareAccept e) {
            if (e.Status != ShareStatus.Accepted || !shareToken.Equals(e.Token)) {
                shareFile = null;
                shareToken = Guid.Empty;
                return;
            }

            byte[] buffer = ArrayPool<byte>.Shared.Rent(client.Socket.FragmentSize);
            try {
                using var stream = shareFile.OpenReadStream(10L * 1024L * 1024L);

                while (true) {
                    int count = await stream.ReadAsync(buffer);
                    if (count == 0) break;
                    await SendAsync(new ClientShareChunk(shareToken, buffer.AsMemory(0, count)));
                }
            }
            finally { ArrayPool<byte>.Shared.Return(buffer); }

            shareFile = null;
            shareToken = Guid.Empty;
        }

        private Task OnServerShare(ServerShareFile e) {
            var user = users.Find(s => s.Guid.Equals(e.Sender));
            if (user is null)
                return Task.CompletedTask;
            return ServerShare?.Invoke(this, new(user, e)) ?? Task.CompletedTask;
        }

        #endregion

        private Task OnException(ChatClient sender, ExceptionEventArgs e) {
            // log
            return Exception?.Invoke(this, e) ?? Task.CompletedTask;
        }

        private async Task OnDisconnected(ChatClient sender, DisconnectEventArgs e) {
            await (Disconnected?.Invoke(this, e) ?? Task.CompletedTask);
            users.ForEach(s => s.IsWriting = false);
            OnPropertyChanged(nameof(UsersWriting));
        }

        public void Dispose() {
            ClearEvents();
            client?.Dispose();
            users.Clear();
            GC.SuppressFinalize(this);
        }

        public async ValueTask DisposeAsync() {
            ClearEvents();
            if (client is not null) {
                await client.DisposeAsync();
                client = null;
            }
            users.Clear();
            GC.SuppressFinalize(this);
        }

        private void ClearEvents() {
            Connecting = null;
            Connected = null;
            Rejected = null;
            ServerProfile = null;
            UserJoined = null;
            UserParted = null;
            PublicMessage = null;
            ServerShare = null;
            Exception = null;
            Disconnected = null;
        }

        public event ChatEventHandler<EventArgs> Connecting;
        public event ChatEventHandler<EventArgs> Connected;
        public event ChatEventHandler<RejectedEventArgs> Rejected;
        public event ChatEventHandler<EventArgs> ServerProfile;
        public event ChatEventHandler<UserEventArgs> UserJoined;
        public event ChatEventHandler<UserEventArgs> UserParted;
        public event ChatEventHandler<MessageEventArgs> PublicMessage;
        public event ChatEventHandler<ShareEventArgs> ServerShare;
        public event ChatEventHandler<ExceptionEventArgs> Exception;
        public event ChatEventHandler<DisconnectEventArgs> Disconnected;
    }

    public class UserEventArgs : EventArgs
    {
        public ZorboUser User { get; private set; }

        public UserEventArgs(ZorboUser user) {
            ArgumentNullException.ThrowIfNull(user, nameof(user));
            User = user;
        }
    }

    public class MessageEventArgs : UserEventArgs
    {
        public string Message { get; private set; }

        public MessageEventArgs(ZorboUser user, string message)
            : base(user) {
            ArgumentNullException.ThrowIfNull(message, nameof(message));
            Message = message;
        }
    }

    public class ShareEventArgs : UserEventArgs 
    {
        public ServerShareFile Share { get; private set; }

        public ShareEventArgs(ZorboUser user, ServerShareFile share)
            : base(user) {
            ArgumentNullException.ThrowIfNull(share, nameof(share));
            Share = share;
        }
    }

    public delegate Task ChatEventHandler<T>(ZorboChat sender, T e) where T : EventArgs;
}