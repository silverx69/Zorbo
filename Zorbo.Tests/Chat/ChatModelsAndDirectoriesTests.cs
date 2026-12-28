using Microsoft.Extensions.DependencyInjection;
using System.Net;
using Zorbo.Chat;
using Zorbo.Chat.Client;
using Zorbo.Chat.Messages;
using Zorbo.Chat.Server;
using Zorbo.Chat.Server.Database;
using Zorbo.Data;
using Zorbo.Net;
using Zorbo.Net.Messages;

namespace Zorbo.Tests.Chat
{
    public class ChatModelsAndDirectoriesTests : IDisposable
    {
        private readonly string tempRoot;

        public ChatModelsAndDirectoriesTests() {
            tempRoot = Path.Combine(Path.GetTempPath(), "ZorboChatModels_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempRoot);
        }

        public void Dispose() {
            if (Directory.Exists(tempRoot))
                Directory.Delete(tempRoot, true);
            GC.SuppressFinalize(this);
        }

        [Fact]
        public void Directories_CreatesSubdirectories_AndRaisesPropertyChangedForAllPaths() {
            string firstDir = Path.Combine(tempRoot, "First");
            string secondDir = Path.Combine(tempRoot, "Second");

            var dirs = new Directories(firstDir);

            Assert.Equal(firstDir, dirs.AppData);
            Assert.Equal(Path.Combine(firstDir, "Certs"), dirs.Certificates);
            Assert.Equal(Path.Combine(firstDir, "Logs"), dirs.Logs);
            Assert.Equal(Path.Combine(firstDir, "Plugins"), dirs.Plugins);
            Assert.Equal(Path.Combine(firstDir, "Uploads"), dirs.Uploads);
            Assert.Equal(AppDomain.CurrentDomain.BaseDirectory, Directories.BaseDirectory);

            Assert.True(Directory.Exists(dirs.AppData));
            Assert.True(Directory.Exists(dirs.Certificates));
            Assert.True(Directory.Exists(dirs.Logs));
            Assert.True(Directory.Exists(dirs.Plugins));
            Assert.True(Directory.Exists(dirs.Uploads));

            var changed = new List<string>();
            dirs.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

            dirs.AppData = secondDir;

            Assert.Equal(
                [nameof(Directories.AppData), nameof(Directories.Certificates), nameof(Directories.Logs), nameof(Directories.Plugins), nameof(Directories.Uploads)],
                changed);
            Assert.True(Directory.Exists(dirs.Certificates));
            Assert.True(Directory.Exists(dirs.Uploads));

            // Setting identical path does not re-fire
            dirs.AppData = secondDir;
            Assert.Equal(5, changed.Count);
        }

        [Fact]
        public void ClientProfile_And_ServerProfile_CloneCopyTrimFlagsValidationAndSerialization() {
            var client = new ClientProfile {
                Guid = Guid.NewGuid(),
                Username = "  Alice  ",
                Age = 28,
                Country = Country.Canada,
                Region = "  Ontario  ",
                Status = "  Coding!  ",
                Flags = SupportFlags.PRIVATE | SupportFlags.SHARING
            };

            Assert.Equal("Alice", client.Username);
            Assert.Equal("Ontario", client.Region);
            Assert.Equal("Coding!", client.Status);
            Assert.True(client.AllowPrivate);
            Assert.True(client.AllowSharing);
            Assert.False(client.AllowAvatars);

            Assert.True(MessageValidator.Validate(client, out _));

            // Empty Guid or 1-char username fails validation
            var invalidClient = new ClientProfile { Guid = Guid.Empty, Username = "A" };
            Assert.False(MessageValidator.Validate(invalidClient, out var errs));
            Assert.Equal(2, errs.Count);

            var clone = client.Clone();
            Assert.NotSame(client, clone);
            Assert.Equal(client.Guid, clone.Guid);
            Assert.Equal(client.Username, clone.Username);
            Assert.Equal(client.Age, clone.Age);
            Assert.Equal(client.Country, clone.Country);
            Assert.Equal(client.Region, clone.Region);
            Assert.Equal(client.Status, clone.Status);
            Assert.Equal(client.Flags, clone.Flags);

            // Derived messages preserve fields
            var ack = new ServerLoginAck(client);
            var joined = new ServerJoined(client);
            var update = new ClientUpdate(client);
            Assert.Equal(client.Guid, ack.Guid);
            Assert.Equal(client.Username, joined.Username);
            Assert.Equal(client.Status, update.Status);

            // BinarySerializer round-trip
            var deserializedClient = BinarySerializer.Deserialize<ClientProfile>(BinarySerializer.Serialize(client));
            Assert.Equal(client.Guid, deserializedClient.Guid);
            Assert.Equal(client.Username, deserializedClient.Username);
            Assert.Equal(client.Country, deserializedClient.Country);
            Assert.Equal(client.Flags, deserializedClient.Flags);

            // ServerProfile
            var server = new ServerProfile {
                Name = "Zorbo Hub",
                Topic = "Be nice!",
                Version = "2.0",
                Language = Language.Spanish,
                Flags = SupportFlags.AVATARS
            };
            Assert.True(server.AllowAvatars);
            Assert.False(server.AllowPrivate);
            Assert.False(server.AllowSharing);
            Assert.True(MessageValidator.Validate(server, out _));

            var serverClone = (ServerProfile)((ICloneable)server).Clone();
            Assert.NotSame(server, serverClone);
            Assert.Equal("Zorbo Hub", serverClone.Name);
            Assert.Equal(Language.Spanish, serverClone.Language);
            Assert.Equal(SupportFlags.AVATARS, serverClone.Flags);
        }

        [Fact]
        public async Task ChatMessages_Settings_EventArgs_AndServiceRegistration_WorkCorrectly() {
            // MessageConverter resolves ChatMessageAttribute IDs and round-trips messages (including Memory<byte>)
            var converter = new MessageConverter();
            Guid token = Guid.NewGuid();
            byte[] chunkData = [1, 2, 3, 4, 5, 6];
            var chunk = new ClientShareChunk(token, chunkData);

            using var writer = new ZBinaryWriter();
            await converter.WriteAsync(writer, chunk, MessageType.Binary);
            using var reader = new ZBinaryReader(await writer.ToArrayAsync());
            var result = await converter.ReadAsync(reader, MessageType.Binary);

            Assert.Equal((ushort)MessageId.CLIENT_SHARE_CHUNK, result.Id);
            var readChunk = Assert.IsType<ClientShareChunk>(result.Message);
            Assert.Equal(token, readChunk.Token);
            Assert.Equal(chunkData, readChunk.Content.ToArray());

            var evt = new ClientReceivedEventArgs(new ReceivedEventArgs(result.Id, result.Message, MessageType.Binary));
            Assert.Equal(MessageId.CLIENT_SHARE_CHUNK, evt.MessageId);
            Assert.Same(readChunk, evt.MessageAs<ClientShareChunk>());

            var attr = BinarySerializer.GetReflectedType(typeof(ServerPublic)).GetAttribute<ChatMessageAttribute>();
            Assert.NotNull(attr);
            Assert.Equal(MessageId.SERVER_PUBLIC, attr.Id);

            // ChatClientSettings & ChatServerSettings property notifications
            var clientSettings = new ChatClientSettings();
            Assert.True(clientSettings.ShowUserlist);
            Assert.True(clientSettings.ShowJoinPart);
            var csProps = new List<string>();
            clientSettings.PropertyChanged += (_, e) => csProps.Add(e.PropertyName);
            clientSettings.ShowUserlist = false;
            clientSettings.ShowJoinPart = false;
            Assert.Equal([nameof(ChatClientSettings.ShowUserlist), nameof(ChatClientSettings.ShowJoinPart)], csProps);

            var serverSettings = new ChatServerSettings();
            Assert.Equal(9999, serverSettings.ListenPort);
            Assert.True(serverSettings.AutoStart);
            Assert.Null(serverSettings.ListenAddress);
            var ssProps = new List<string>();
            serverSettings.PropertyChanged += (_, e) => ssProps.Add(e.PropertyName);
            serverSettings.ListenPort = 8888;
            serverSettings.ListenAddress = IPAddress.Loopback;
            serverSettings.AutoStart = false;
            Assert.Equal(
                [nameof(ChatServerSettings.ListenPort), nameof(ChatServerSettings.ListenAddress), nameof(ChatServerSettings.AutoStart)],
                ssProps);

            // DI extension AddChatServer
            string diDir = Path.Combine(tempRoot, "DiServer");
            var services = new ServiceCollection();
            services.AddChatServer(diDir);
            await using var provider = services.BuildServiceProvider();

            var resolvedDirs = provider.GetRequiredService<IDirectories>();
            var resolvedServer = provider.GetRequiredService<ChatServer>();
            Assert.Equal(diDir, resolvedDirs.AppData);
            Assert.False(resolvedServer.IsRunning);
            Assert.Empty(resolvedServer.Clients);
        }

#pragma warning disable xUnit2024 // Do not use boolean asserts for simple equality tests
        [Fact]
        public void DatabaseEntities_EqualityByNonZeroId_WorksCorrectly() {
            var c1 = new Channel("general", true) { Id = 5 };
            var c2 = new Channel("renamed", false) { Id = 5 };
            var c3 = new Channel("other", false) { Id = 6 };

            Assert.True(c1.Equals(c2));
            Assert.True(c1 == c2);
            Assert.False(c1 != c2);
            Assert.Equal(c1.GetHashCode(), c2.GetHashCode());
            Assert.False(c1 == c3);
            Assert.True(c1 != c3);
            Assert.False(c1.Equals(null));
            Assert.False(c1 == null);
            Assert.True(c1 != null);
            Assert.True((Channel)null == (Channel)null);
        }

        /// <summary>
        /// BUG: Fixed.
        /// </summary>
        [Fact]
        public void DatabaseEntities_WithDefaultZeroId_ShouldNotEqualNull() {
            var channel = new Channel("general", true); // Id == 0
            var message = new Message { Content = "hi" }; // Id == 0
            var profile = new Profile(); // Id == 0
            var upload = new Upload { FileName = "a.png" }; // Id == 0

            Assert.False(channel.Equals(null));
            Assert.False(channel == null);
            Assert.True(channel != null);

            Assert.False(message.Equals(null));
            Assert.False(message == null);

            Assert.False(profile.Equals(null));
            Assert.False(profile == null);

            Assert.False(upload.Equals(null));
            Assert.False(upload == null);
        }
#pragma warning restore xUnit2024 // Do not use boolean asserts for simple equality tests
    }
}
