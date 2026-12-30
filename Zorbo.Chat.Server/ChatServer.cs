using Microsoft.AspNetCore.StaticFiles;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using System.Buffers;
using System.Net;
using System.Security.Cryptography.X509Certificates;
using Zorbo.Chat.Messages;
using Zorbo.Chat.Server.Database;
using Zorbo.Collections;
using Zorbo.Net;
using Zorbo.Net.Messages;

namespace Zorbo.Chat.Server
{
    public partial class ChatServer : Observable, IDisposable, IAsyncDisposable
    {
        Timer timer;
        ZorboSocket listener;
        List<IPAddress> localAddresses;
        ChatServerSettings settings = null;

        readonly string configFile;
        readonly IDirectories directories;
        
        readonly ObservableStack<ushort> idPool;
        readonly ObservableList<Pending> pending;
        readonly ObservableList<ChatClient> clients;
        readonly ReadOnlyObservableList<ChatClient> clientsRO;

        public bool IsRunning {
            get { return listener?.IsListening ?? false; }
        }

        public IPEndPoint LocalEndPoint {
            get { return listener?.LocalEndPoint; }
        }

        public ChatServerSettings Settings {
            get { return settings; }
            protected set { SetProperty(ref settings, value); }
        }

        public ReadOnlyObservableList<ChatClient> Clients {
            get { return clientsRO; }
        }

        protected PooledDbContextFactory<Database> DbFactory {
            get;
            set;
        }

        class Pending :
            IEquatable<Pending>,
            IEquatable<IZorboSocket>,
            IDisposable,
            IAsyncDisposable
        {
            public IZorboSocket Socket { get; set; }
            public DateTime JoinTime { get; set; }

            public Pending() {
                JoinTime = DateTime.Now;
            }

            public Pending(IZorboSocket socket)
                : this() {
                Socket = socket;
            }

            public bool Equals(IZorboSocket other) {
                return ReferenceEquals(Socket, other);
            }

            public bool Equals(Pending other) {
                return Equals(other?.Socket);
            }

            public override bool Equals(object obj) {
                if (obj is IZorboSocket zsocket)
                    return Equals(zsocket);

                return Equals(obj as Pending);
            }

            public override int GetHashCode() {
                return HashCode.Combine(Socket);
            }

            public void Dispose() {
                Socket?.Dispose();
            }

            public ValueTask DisposeAsync() {
                return Socket?.DisposeAsync() ?? ValueTask.CompletedTask;
            }
        }

        public ChatServer() 
            : this(new Directories()) { }

        public ChatServer(IDirectories directories) {
            ArgumentNullException.ThrowIfNull(directories, nameof(directories));
            this.idPool = [];
            this.pending = [];
            this.clients = new(false);
            this.clientsRO = new(clients);
            this.directories = directories;
            this.configFile = Path.Combine(directories.AppData, "config.json");
        }

        public void LoadSettings() {
            Settings = Persistence.Load<ChatServerSettings>(configFile, MessageType.Text);
        }

        public async Task LoadSettingsAsync() {
            Settings = await Persistence.LoadAsync<ChatServerSettings>(configFile, MessageType.Text);
        }

        public void SaveSettings() {
            Persistence.Save(Settings, configFile, MessageType.Text);
        }

        public Task SaveSettingsAsync() {
            return Persistence.SaveAsync(Settings, configFile, MessageType.Text);
        }

        public void Start() {
            if (IsRunning) return;
            if (Settings is null)
                LoadSettings();

            string dbfile = Path.Combine(directories.AppData, "Zorbo.Chat.db");

            var options = new DbContextOptionsBuilder<Database>()
                .UseSqlite($"Data Source={dbfile}")
                .Options;

            DbFactory = new PooledDbContextFactory<Database>(options, 10);

            if (!File.Exists(dbfile)) {
                using var ctx = DbFactory.CreateDbContext();
                ctx.Database.EnsureCreated();
                Channels.Add(ctx, new("general", true)).Wait();
            }

            localAddresses = Network.GetLocalAddresses();
            CreateListener();
        }

        public async Task StartAsync() {
            if (IsRunning) return;
            if (Settings is null)
                await LoadSettingsAsync();

            string dbfile = Path.Combine(directories.AppData, "Zorbo.Chat.db");

            var options = new DbContextOptionsBuilder<Database>()
                .UseSqlite($"Data Source={dbfile}")
                .Options;

            DbFactory = new PooledDbContextFactory<Database>(options, 10);

            if (!File.Exists(dbfile)) {
                using var ctx = DbFactory.CreateDbContext();
                await ctx.Database.EnsureCreatedAsync();
                await Channels.Add(ctx, new("general", true));
            }

            localAddresses = await Network.GetLocalAddressesAsync();
            CreateListener();
        }

        private void CreateListener() {
            timer = new Timer(UpdateTimer, null, 5000, 5000);

            listener = new ZorboSocket();
            
            listener.IsSecureSocket = true;
            listener.ReadControlMessages = true;
            listener.Certificate = GenerateCertificate();

            listener.Accepted += this.OnListenerAccepted;
            listener.Rejected += this.OnListenerRejected;
            listener.Exception += this.OnListenerException;

            listener.Bind(new IPEndPoint(Settings.ListenAddress ?? IPAddress.IPv6Any, Settings.ListenPort));
            OnPropertyChanged(nameof(LocalEndPoint));

            listener.Listen();
            listener.BeginAccept();

            OnPropertyChanged(nameof(IsRunning));
        }

        private void UpdateTimer(object state) {
            var now = DateTime.Now;
            foreach(var client in pending) {
                if (now.Subtract(client.JoinTime).TotalMinutes > 1.0d)
                    client.Socket.Disconnect();
            }

            foreach(var client in clientsRO) {
                if (now.Subtract(client.LastUpdate).TotalMinutes >= 5d) {
                    client.Disconnect(CloseStatus.PolicyViolation);
                    continue;
                }
                if (now.Subtract(client.LastHeartbeat).TotalSeconds >= 30d) {
                    client.LastHeartbeat = now;
                    client.SendHearbeat(now);
                    continue;
                }
                if (client.Upload is not null && client.Upload.IsExpired)
                    client.DisposeUpload();
            }
        }

        public void Stop() {
            if (timer is not null) {
                timer.Change(Timeout.Infinite, Timeout.Infinite);
                timer.Dispose();
                timer = null;
            }

            if (listener is not null) { 
                listener.Dispose();
                listener = null;
                OnPropertyChanged(nameof(LocalEndPoint));
            }

            pending.ForEach(s => s.Dispose());
            pending.Clear();

            clientsRO.ForEach(s => s.Dispose());
            clients.Clear();
            OnPropertyChanged(nameof(Clients));

            SaveSettings();
            OnPropertyChanged(nameof(IsRunning));
        }

        public async Task StopAsync() {
            if (timer is not null) {
                timer.Change(Timeout.Infinite, Timeout.Infinite);
                await timer.DisposeAsync();
                timer = null;
            }
            if (listener is not null) {
                await listener.DisposeAsync();
                listener = null;
            }

            foreach (var s in pending)
                await s.DisposeAsync();
            pending.Clear();

            foreach (var s in clientsRO)
                await s.DisposeAsync();
            clients.Clear();
            OnPropertyChanged(nameof(Clients));

            await SaveSettingsAsync();
            OnPropertyChanged(nameof(IsRunning));
        }

        // temporary-ish
        // if the server name or public address changes this needs to be updated
        private X509Certificate2 GenerateCertificate() {
            if (string.IsNullOrEmpty(Settings.Certificate.Filename))
                Settings.Certificate.Filename = "server.pfx";

            string path = Path.Combine(directories.Certificates, Settings.Certificate.Filename);
            string password = Settings.Certificate.Password.ToNativeString();

            if (!File.Exists(path)) {
                return Certificates.Generate(new CertGenerationOptions() {
                    Name = Settings.Profile.Name,
                    Password = password,
                    LocalAddresses = Network.GetLocalAddresses(),
                    PrivateFile = path,
                    PublicFile = Path.Combine(directories.Certificates, "server.pub.cer")
                });
            }
            return X509CertificateLoader.LoadPkcs12FromFile(
                path,
                password,
                // required if using ApplicationPoolIdentity on IIS
                X509KeyStorageFlags.MachineKeySet
            );
        }

        public void Send(Predicate<ChatClient> predicate, object message) {
            foreach (var client in clientsRO)
                if (predicate(client)) client.Send(message);
        }

        public async Task SendAsync(Predicate<ChatClient> predicate, object message) {
            foreach (var client in clientsRO)
                if (predicate(client)) await client.SendAsync(message);
        }

        private Task OnListenerAccepted(IZorboSocket sender, AcceptEventArgs e) {
            var client = e.Socket;

            client.Received += OnPendingReceived;
            client.HttpRequest += OnPendingHttpRequest;
            client.Exception += OnPendingException;
            client.Disconnected += OnPendingDisconnected;

            pending.Add(new Pending(client));

            client.BeginReceive();
            return Task.CompletedTask;
        }

        private Task OnListenerRejected(IZorboSocket sender, RejectedEventArgs e) {
            //throw e.Exception;
            return Task.CompletedTask;
        }

        private Task OnListenerException(IZorboSocket sender, ExceptionEventArgs e) {
            //throw e.Exception;
            return Task.CompletedTask;
        }

        #region " Pending Connections "

        private async Task OnPendingReceived(IZorboSocket sender, ReceivedEventArgs e) {
            // must be a login message of some type
            if (e.Message is not ClientProfile login) {
                sender.Disconnect(CloseStatus.PolicyViolation);
                return;
            }

            if (MessageValidator.Validate(login, out var results)) {
                var client = new ChatClient(sender, e.MessageType);

                client.Received += OnClientReceived;
                client.Exception += OnClientException;
                client.Disconnected += OnClientDisconnected;

                sender.Received -= OnPendingReceived;
                sender.HttpRequest -= OnPendingHttpRequest;
                sender.Exception -= OnPendingException;
                sender.Disconnected -= OnPendingDisconnected;

                pending.Remove(s => s.Equals(sender));

                await OnClientLogin(client, login);
            }
            else {
                sender.Send(new ServerError(results[0].ErrorMessage), e.MessageType);
                sender.Disconnect(CloseStatus.ProtocolError);
            }
        }

        private async Task OnPendingHttpRequest(IZorboSocket sender, HttpRequestEventArgs e) {
            switch (e.Method) {
                case "HEAD":
                case "GET": {
                    var finfo = new FileInfo(Path.Combine(directories.Uploads, e.Resource));
                    if (!finfo.Exists) {
                        sender.Send((Raw)HttpHelper.ResponseHeaderBytes(HttpStatusCode.NotFound));
                        sender.Disconnect();
                        return;
                    }

                    string contentType = GetContentType(finfo.Name);

                    if (string.IsNullOrEmpty(contentType)) {
                        sender.Send((Raw)HttpHelper.ResponseHeaderBytes(HttpStatusCode.UnsupportedMediaType));
                        sender.Disconnect();
                        return;
                    }

                    var headers = new Dictionary<string, string> {
                        { "Content-Type", contentType },
                        { "Cache-Control", "max-age=2592000, immutable" }
                    };
                    /*
                    bool gzip = false;

                    if (e.Headers.TryGetValue("ACCEPT-ENCODING", out string encoding)) {
                        if (encoding.Contains("gzip")) {
                            // other validation is needed
                            gzip = true;
                            headers.Add("Content-Encoding", "gzip");
                        }
                    }
                    */
                    using var stream = new FileStream(
                        finfo.FullName, FileMode.Open, FileAccess.Read, FileShare.Read, sender.FragmentSize, true);

                    headers.Add("Content-Length", stream.Length.ToString());
                    sender.Send((Raw)HttpHelper.ResponseHeaderBytes(HttpStatusCode.OK, extra_headers: [.. headers]));

                    if (e.Method == "GET") {
                        byte[] buffer = ArrayPool<byte>.Shared.Rent(sender.FragmentSize);
                        try {
                            // using SendAsync here so we can reuse the buffer and not flood the queue
                            while (true) {
                                int count = await stream.ReadAsync(buffer);
                                if (count == 0) break;
                                await sender.SendAsync(new Raw(buffer, 0, count));
                            }
                        }
                        finally { ArrayPool<byte>.Shared.Return(buffer); }
                    }
                    break;
                }
                /*
                case "POST": {
                    break;
                }
                */
                default:
                    sender.Send((Raw)HttpHelper.ResponseHeaderBytes(HttpStatusCode.MethodNotAllowed));
                    break;
            }
            sender.Disconnect();
        }

        private Task OnPendingException(IZorboSocket sender, ExceptionEventArgs e) {
            //throw e.Exception;
            return Task.CompletedTask;
        }

        private async Task OnPendingDisconnected(IZorboSocket sender, DisconnectEventArgs e) {
            pending.Remove(s => s.Equals(sender));
            await sender.DisposeAsync();
        }

        #endregion

        #region " ChatClient Connections "

        private async Task OnClientLogin(ChatClient sender, ClientProfile login) {
            using var ctx = await DbFactory.CreateDbContextAsync();

            var candidate = new Profile(login) {
                Address = sender.RemoteEndPoint.Address
            };

            var profile = await Profiles.Find(ctx, candidate);

            if (profile is null)
                profile = await Profiles.Add(ctx, candidate);

            else if (profile.Banned) {
                sender.Send(new ServerError("You are banned from this server."));
                sender.Disconnect(CloseStatus.PolicyViolation);
                return;
            }
            else {
                profile.CopyFrom(candidate);
                profile.Address = candidate.Address;
                profile = await Profiles.Update(ctx, profile);
            }

            sender.Profile = profile;
            sender.Channel = await Channels.Default(ctx);
            sender.IsLocalHost = localAddresses.Any(s => s.Equals(sender.RemoteEndPoint.Address));

            sender.Send(new ServerLoginAck(sender.Profile));
            sender.Send(Settings.Profile);

            var userlist = new ServerUserlist();
            var userjoin = new ServerJoined(sender.Profile);

            lock (clients.SyncRoot) {
                foreach (var client in clients) {
                    if (client.Channel == sender.Channel) {
                        client.Send(userjoin);
                        userlist.Users.Add(client.Profile);
                    }
                }
                userlist.Users.Add(sender.Profile);
                sender.Send(userlist);
                clients.Add(sender);
            }
            OnPropertyChanged(nameof(Clients));
        }

        private async Task OnClientReceived(ChatClient sender, ClientReceivedEventArgs e) {
            sender.LastUpdate = DateTime.Now;

            if (e.Message is ControlMessage) {
                //OnClientControlMessage(sender, e);
                return;
            }

            switch (e.MessageId) {
                case MessageId.CLIENT_ADMIN:
                    break;
                case MessageId.CLIENT_UPDATE:
                    break;
                case MessageId.CLIENT_PING:
                    sender.Send(e.Message);
                    break;
                case MessageId.CLIENT_WRITING: {
                    Send((s) => s.Channel == sender.Channel,
                        new ServerWriting() {
                            Sender = sender.Profile.Guid,
                            IsWriting = e.MessageAs<ClientWriting>().IsWriting
                        }
                    );
                    break;
                }
                case MessageId.CLIENT_PUBLIC: {
                    var textMsg = e.MessageAs<ClientPublic>();
                    using var ctx = await DbFactory.CreateDbContextAsync();

                    Message msg = await Messages.Add(ctx, new() {
                        ChannelId = sender.Channel.Id,
                        SenderId = sender.Profile.Id,
                        Type = DbMessageType.Public,
                        Content = textMsg.Message
                    });

                    Send((s) => s.Channel == sender.Channel,
                        new ServerPublic() {
                            Id = msg.Id,
                            Sender = sender.Profile.Guid,
                            Message = textMsg.Message
                        }
                    );
                    break;
                }
                case MessageId.CLIENT_PRIVATE: {
                    var privMsg = e.MessageAs<ClientPrivate>();
                    var receiver = clients.FirstOrDefault(s => s.Profile.Guid.Equals(privMsg.Target));

                    if (receiver is null)
                        sender.Send(new ServerPrivateError() {
                            Target = privMsg.Target,
                            Code = PrivateError.Offline
                        });
                    else {
                        using var ctx = await DbFactory.CreateDbContextAsync();

                        Message msg = await Messages.Add(ctx, new() {
                            SenderId = sender.Profile.Id,
                            ReceiverId = receiver.Profile.Id,
                            Type = DbMessageType.Private,
                            Content = privMsg.Message
                        });

                        receiver.Send(new ServerPrivate() {
                            Id = msg.Id,
                            Sender = sender.Profile.Guid,
                            Message = privMsg.Message
                        });
                    }
                    break;
                }
                case MessageId.CLIENT_SHARE_START: {
                    var share = e.MessageAs<ClientShareStart>();

                    if (!Settings.Profile.AllowSharing) {
                        sender.Send(new ServerShareAccept() {
                            Token = share.Token,
                            Status = ShareStatus.NotAllowed
                        });
                        return;
                    }

                    if (!IsSupportedMimeType(share.MimeType)) {
                        sender.Send(new ServerShareAccept() {
                            Token = share.Token,
                            Status = ShareStatus.InvalidType
                        });
                        return;
                    }

                    if (share.FileSize > sender.Socket.MaxMessageSize) {
                        sender.Send(new ServerShareAccept() {
                            Token = share.Token,
                            Status = ShareStatus.InvalidFileSize
                        });
                        return;
                    }

                    using var ctx = await DbFactory.CreateDbContextAsync();
                    Upload upload = await Uploads.Find(ctx, share.FileHash);

                    if (upload is not null) {
                        // let the client know not to upload
                        sender.Send(new ServerShareAccept() {
                            Token = share.Token,
                            Status = ShareStatus.AlreadyExists
                        });
                        // share the existing file 
                        Send((s) => s.Channel == sender.Channel,
                            new ServerShareFile() {
                                Sender = sender.Profile.Guid,
                                Path = upload.FileName
                            }
                        );
                        return;
                    }

                    await sender.CreateUpload(share);

                    sender.Send(new ServerShareAccept() {
                        Token = share.Token,
                        Status = ShareStatus.Accepted
                    });
                    break;
                }
                case MessageId.CLIENT_SHARE_CHUNK: {
                    var share = e.MessageAs<ClientShareChunk>();

                    if (sender.Upload is null || sender.Upload.IsExpired) {
                        sender.Send(new ServerShareError() {
                            Token = share.Token,
                            Error = ShareError.Expired
                        });
                        // let update timer clean up the upload stream if it exists
                        return;
                    }

                    if (!sender.Upload.Token.Equals(share.Token)) {
                        sender.Send(new ServerShareError() {
                            Token = share.Token,
                            Error = ShareError.InvalidToken
                        });
                        // this is a chunk from a share other than the currenly active one
                        return;
                    }

                    await sender.Upload.WriteAsync(share.Content);

                    if (sender.Upload.IsComplete) {
                        try {
                            string hashString = await sender.Upload.HashAsync();

                            if (!sender.Upload.FileHash.Equals(hashString)) {
                                sender.Send(new ServerShareError() {
                                    Token = share.Token,
                                    Error = ShareError.InvalidHash
                                });
                                return;
                            }

                            using var ctx = await DbFactory.CreateDbContextAsync();
                            Upload upload = await Uploads.Find(ctx, hashString);

                            if (upload is null) {
                                upload = new Upload() {
                                    FileHash = hashString,
                                    FileName = hashString.ToBase64URIString() + GetExtension(sender.Upload.MimeType)
                                };

                                using var fileStream = new FileStream(
                                    Path.Combine(directories.Uploads, upload.FileName),
                                    FileMode.Create, FileAccess.Write, FileShare.None, 8192, true);

                                await sender.Upload.CopyToAsync(fileStream);
                                await fileStream.FlushAsync();

                                await Uploads.Add(ctx, upload);
                            }

                            Send((s) => s.Channel == sender.Channel,
                                new ServerShareFile() {
                                    Sender = sender.Profile.Guid,
                                    Path = upload.FileName
                                }
                            );
                        }
                        finally { await sender.DisposeUploadAsync(); }
                    }
                    break;
                }
                default:
                    // unknown client message, disconnect
                    sender.Disconnect(CloseStatus.InvalidMessageType);
                    break;
            }
        }

        private Task OnClientException(ChatClient sender, ExceptionEventArgs e) {
            //throw e.Exception;
            return Task.CompletedTask;
        }

        private async Task OnClientDisconnected(ChatClient sender, DisconnectEventArgs e) {
            if (clients.Remove(sender)) {
                Send((s) => s.Channel == sender.Channel,
                    new ServerParted(sender.Profile.Guid));
                OnPropertyChanged(nameof(Clients));
            }
            await sender.DisposeAsync();
        }

        #endregion

        public void Dispose() {
            Stop();
            GC.SuppressFinalize(this);
        }

        public async ValueTask DisposeAsync() {
            await StopAsync();
            GC.SuppressFinalize(this);
        }


        private static bool IsSupportedMimeType(string contentType) {
            return !string.IsNullOrEmpty(GetExtension(contentType));
        }

        private static string GetExtension(string contentType) {
            if (contentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase)) {
                switch (contentType) {
                    // mapping returns .jpe which is fairly uncommon for jpeg
                    case "image/jpg":
                    case "image/jpeg": return ".jpg";
                    default:
                        return ContentTypeProvider
                            .Mappings
                            .FirstOrDefault(kvp => kvp.Value.Equals(contentType, StringComparison.OrdinalIgnoreCase))
                            .Key ?? null;
                }
            }
            return null;
        }

        private static string GetContentType(string filename) {
            if (!ContentTypeProvider.TryGetContentType(filename, out string mime))
                return string.Empty;
            return mime;
        }

        static readonly FileExtensionContentTypeProvider ContentTypeProvider = new();
    }
}
