using Microsoft.Data.Sqlite;
using System.ComponentModel.DataAnnotations;
using System.Net;
using System.Security.Cryptography;
using Zorbo.Chat;
using Zorbo.Chat.Messages;
using Zorbo.Chat.Server;
using Zorbo.Collections;
using Zorbo.Net;
using ClientChatClient = Zorbo.Chat.Client.ChatClient;

namespace Zorbo.Tests.Chat
{
    public class ChatClientServerTests : IAsyncLifetime
    {
        private static readonly TimeSpan TestTimeout = TimeSpan.FromSeconds(15);

        private string tempDir;
        private Directories directories;
        private ChatServer server;

        public async ValueTask InitializeAsync() {
            tempDir = Path.Combine(Path.GetTempPath(), "ZorboChatServerTests_" + Guid.NewGuid().ToString("N"));
            directories = new Directories(tempDir);
            server = new ChatServer(directories);

            await server.LoadSettingsAsync();
            // Use ephemeral port 0 to prevent port collisions across test runs
            server.Settings.ListenPort = 0;
            server.Settings.Profile.Name = "ZorboTestServer";
            server.Settings.Profile.Topic = "Welcome to the test server!";

            await server.StartAsync();
        }

        public async ValueTask DisposeAsync() {
            if (server is not null)
                await server.DisposeAsync();

            SqliteConnection.ClearAllPools();

            if (Directory.Exists(tempDir)) {
                try { Directory.Delete(tempDir, true); }
                catch { }
            }
            GC.SuppressFinalize(this);
        }

        /// <summary>
        /// ChatClient connects over TLS to ChatServer, logs in with ClientProfile, receives
        /// SERVER_LOGIN_ACK, SERVER_PROFILE, and SERVER_USERLIST, then sends ClientPublic and
        /// a self-targeted ClientPrivate and receives SERVER_PUBLIC and SERVER_PRIVATE.
        /// </summary>
        [Fact]
        public async Task ChatServer_And_ChatClient_LoginPublicAndSelfPrivate_Succeeds() {
            Assert.True(server.IsRunning);
            Assert.NotNull(server.LocalEndPoint);
            Assert.True(server.LocalEndPoint.Port > 0);

            var chatClientUsers = new ObservableList<ClientProfile>();
            Guid userGuid = Guid.NewGuid();

            var loginAckTcs = new TaskCompletionSource<ServerLoginAck>(TaskCreationOptions.RunContinuationsAsynchronously);
            var serverProfileTcs = new TaskCompletionSource<ServerProfile>(TaskCreationOptions.RunContinuationsAsynchronously);
            var userlistTcs = new TaskCompletionSource<ServerUserlist>(TaskCreationOptions.RunContinuationsAsynchronously);
            var publicMsgTcs = new TaskCompletionSource<ServerPublic>(TaskCreationOptions.RunContinuationsAsynchronously);
            var privateMsgTcs = new TaskCompletionSource<ServerPrivate>(TaskCreationOptions.RunContinuationsAsynchronously);
            var errorTcs = new TaskCompletionSource<Exception>(TaskCreationOptions.RunContinuationsAsynchronously);

            await using var client = new ClientChatClient {
                CertificateCallback = Certificates.SelfSignedValidationCallback
            };

            client.Connected += (sender, _) => {
                sender.Send(new ClientProfile {
                    Guid = userGuid,
                    Username = "ZorboUser",
                    Age = 99,
                    Country = Country.Canada,
                    Region = "Awkward",
                    Status = "I really like using Zorbo!",
                    Flags = SupportFlags.ALL
                });
                return Task.CompletedTask;
            };
            client.Rejected += (_, e) => {
                errorTcs.TrySetException(e.Exception);
                return Task.CompletedTask;
            };
            client.Exception += (_, e) => {
                errorTcs.TrySetException(e.Exception);
                return Task.CompletedTask;
            };
            client.Received += (sender, e) => {
                switch (e.MessageId) {
                    case MessageId.SERVER_LOGIN_ACK:
                        var ack = e.MessageAs<ServerLoginAck>();
                        chatClientUsers.Clear();
                        chatClientUsers.Add(new ClientProfile(ack));
                        loginAckTcs.TrySetResult(ack);
                        sender.Send(new ClientPublic("Hello everyone!"));
                        sender.Send(new ClientPrivate(ack.Guid, "Hello to myself!"));
                        break;
                    case MessageId.SERVER_PROFILE:
                        serverProfileTcs.TrySetResult(e.MessageAs<ServerProfile>());
                        break;
                    case MessageId.SERVER_USERLIST:
                        var list = e.MessageAs<ServerUserlist>();
                        chatClientUsers.AddRange(list.Users);
                        userlistTcs.TrySetResult(list);
                        break;
                    case MessageId.SERVER_PUBLIC:
                        publicMsgTcs.TrySetResult(e.MessageAs<ServerPublic>());
                        break;
                    case MessageId.SERVER_PRIVATE:
                        privateMsgTcs.TrySetResult(e.MessageAs<ServerPrivate>());
                        break;
                }
                return Task.CompletedTask;
            };

            client.Connect(IPAddress.IPv6Loopback, server.LocalEndPoint.Port);

            var allExpected = Task.WhenAll(
                loginAckTcs.Task,
                serverProfileTcs.Task,
                userlistTcs.Task,
                publicMsgTcs.Task,
                privateMsgTcs.Task);

            var completed = await Task.WhenAny(allExpected, errorTcs.Task).WaitAsync(TestTimeout);
            await completed;

            Assert.True(client.IsConnected);
            Assert.True(client.IsSecureSocket);
            Assert.Single(server.Clients);

            var loginAck = await loginAckTcs.Task;
            Assert.Equal(userGuid, loginAck.Guid);
            Assert.Equal("ZorboUser", loginAck.Username);
            Assert.Equal((byte)99, loginAck.Age);
            Assert.Equal(Country.Canada, loginAck.Country);
            Assert.Equal("Awkward", loginAck.Region);
            Assert.Equal("I really like using Zorbo!", loginAck.Status);

            var srvProfile = await serverProfileTcs.Task;
            Assert.Equal("ZorboTestServer", srvProfile.Name);
            Assert.Equal("Welcome to the test server!", srvProfile.Topic);

            var userlist = await userlistTcs.Task;
            var profile = Assert.Single(userlist.Users);
            Assert.Equal(userGuid, profile.Guid);

            var pub = await publicMsgTcs.Task;
            Assert.Equal(userGuid, pub.Sender);
            Assert.Equal("Hello everyone!", pub.Message);
            Assert.True(pub.Id > 0);

            var priv = await privateMsgTcs.Task;
            Assert.Equal(userGuid, priv.Sender);
            Assert.Equal("Hello to myself!", priv.Message);
            Assert.True(priv.Id > 0);
        }

        /// <summary>
        /// verifies HTTPS GET / HEAD / missing file / unsupported extension / disallowed method.
        /// </summary>
        [Fact]
        public async Task ChatServer_HttpRequests_ServeUploadedFilesAndReturnAppropriateStatusCodes() {
            // Minimal valid 1x1 PNG file bytes
            byte[] pngBytes = [
                0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A,
                0x00, 0x00, 0x00, 0x0D, 0x49, 0x48, 0x44, 0x52,
                0x00, 0x00, 0x00, 0x01, 0x00, 0x00, 0x00, 0x01,
                0x08, 0x02, 0x00, 0x00, 0x00, 0x90, 0x77, 0x53, 0xDE
            ];
            await File.WriteAllBytesAsync(Path.Combine(directories.Uploads, "ss.png"), pngBytes);
            await File.WriteAllBytesAsync(Path.Combine(directories.Uploads, "file.unknownext"), [1, 2, 3]);

            using var handler = new HttpClientHandler {
                ServerCertificateCustomValidationCallback = Certificates.SelfSignedValidationCallback
            };
            using var httpClient = new HttpClient(handler);
            string baseUrl = $"https://[::1]:{server.LocalEndPoint.Port}";

            // GET existing ss.png -> 200 OK with exact bytes
            using (var getResp = await httpClient.GetAsync($"{baseUrl}/ss.png").WaitAsync(TestTimeout)) {
                Assert.Equal(HttpStatusCode.OK, getResp.StatusCode);
                Assert.Equal("image/png", getResp.Content.Headers.ContentType?.MediaType);
                Assert.Equal(pngBytes.Length, getResp.Content.Headers.ContentLength);
                Assert.Equal(pngBytes, await getResp.Content.ReadAsByteArrayAsync());
            }

            // HEAD existing ss.png -> 200 OK with Content-Length header and empty body
            using (var headReq = new HttpRequestMessage(HttpMethod.Head, $"{baseUrl}/ss.png"))
            using (var headResp = await httpClient.SendAsync(headReq).WaitAsync(TestTimeout)) {
                Assert.Equal(HttpStatusCode.OK, headResp.StatusCode);
                Assert.Equal("image/png", headResp.Content.Headers.ContentType?.MediaType);
                Assert.Equal(pngBytes.Length, headResp.Content.Headers.ContentLength);
            }

            // GET missing file -> 404 NotFound
            using (var notFound = await httpClient.GetAsync($"{baseUrl}/does-not-exist.png").WaitAsync(TestTimeout)) {
                Assert.Equal(HttpStatusCode.NotFound, notFound.StatusCode);
            }

            // GET unknown extension -> 415 UnsupportedMediaType
            using (var unsupported = await httpClient.GetAsync($"{baseUrl}/file.unknownext").WaitAsync(TestTimeout)) {
                Assert.Equal(HttpStatusCode.UnsupportedMediaType, unsupported.StatusCode);
            }

            // POST -> 405 MethodNotAllowed
            using (var postResp = await httpClient.PostAsync($"{baseUrl}/ss.png", new ByteArrayContent([1])).WaitAsync(TestTimeout)) {
                Assert.Equal(HttpStatusCode.MethodNotAllowed, postResp.StatusCode);
            }
        }

        [Fact]
        public async Task ChatServer_MultiUserJoinWritingPingPrivateOfflineAndPart_WorkEndToEnd() {
            Guid aliceId = Guid.NewGuid();
            Guid bobId = Guid.NewGuid();

            var aliceLoggedIn = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var aliceSawBobJoin = new TaskCompletionSource<ServerJoined>(TaskCreationOptions.RunContinuationsAsynchronously);
            var aliceSawBobPart = new TaskCompletionSource<ServerParted>(TaskCreationOptions.RunContinuationsAsynchronously);
            var aliceSawWriting = new TaskCompletionSource<ServerWriting>(TaskCreationOptions.RunContinuationsAsynchronously);
            var aliceGotPm = new TaskCompletionSource<ServerPrivate>(TaskCreationOptions.RunContinuationsAsynchronously);
            var aliceGotOfflineErr = new TaskCompletionSource<ServerPrivateError>(TaskCreationOptions.RunContinuationsAsynchronously);
            var aliceGotPing = new TaskCompletionSource<ClientPing>(TaskCreationOptions.RunContinuationsAsynchronously);

            await using var alice = new ClientChatClient {
                CertificateCallback = Certificates.SelfSignedValidationCallback
            };
            alice.Received += (_, e) => {
                switch (e.MessageId) {
                    case MessageId.SERVER_USERLIST:
                        aliceLoggedIn.TrySetResult(true);
                        break;
                    case MessageId.SERVER_JOINED:
                        aliceSawBobJoin.TrySetResult(e.MessageAs<ServerJoined>());
                        break;
                    case MessageId.SERVER_PARTED:
                        aliceSawBobPart.TrySetResult(e.MessageAs<ServerParted>());
                        break;
                    case MessageId.SERVER_WRITING:
                        aliceSawWriting.TrySetResult(e.MessageAs<ServerWriting>());
                        break;
                    case MessageId.SERVER_PRIVATE:
                        aliceGotPm.TrySetResult(e.MessageAs<ServerPrivate>());
                        break;
                    case MessageId.SERVER_PRIVATE_ERROR:
                        aliceGotOfflineErr.TrySetResult(e.MessageAs<ServerPrivateError>());
                        break;
                    case MessageId.CLIENT_PING:
                        aliceGotPing.TrySetResult(e.MessageAs<ClientPing>());
                        break;
                }
                return Task.CompletedTask;
            };

            await alice.ConnectAsync(new Uri($"wss://[::1]:{server.LocalEndPoint.Port}")).WaitAsync(TestTimeout);
            await alice.SendAsync(new ClientProfile { Guid = aliceId, Username = "Alice" }).WaitAsync(TestTimeout);
            await aliceLoggedIn.Task.WaitAsync(TestTimeout);

            // Second client Bob joins
            var bobLoggedIn = new TaskCompletionSource<ServerUserlist>(TaskCreationOptions.RunContinuationsAsynchronously);
            await using var bob = new ClientChatClient {
                CertificateCallback = Certificates.SelfSignedValidationCallback
            };
            bob.Received += (_, e) => {
                if (e.MessageId == MessageId.SERVER_USERLIST)
                    bobLoggedIn.TrySetResult(e.MessageAs<ServerUserlist>());
                return Task.CompletedTask;
            };

            await bob.ConnectAsync(IPAddress.IPv6Loopback, server.LocalEndPoint.Port).WaitAsync(TestTimeout);
            await bob.SendAsync(new ClientProfile { Guid = bobId, Username = "Bob" }).WaitAsync(TestTimeout);

            var joined = await aliceSawBobJoin.Task.WaitAsync(TestTimeout);
            Assert.Equal(bobId, joined.Guid);
            Assert.Equal("Bob", joined.Username);

            var bobUsers = await bobLoggedIn.Task.WaitAsync(TestTimeout);
            Assert.Equal(2, bobUsers.Users.Count);

            // Bob sends writing indicator and PM to Alice
            await bob.SendAsync(new ClientWriting(true)).WaitAsync(TestTimeout);
            var writing = await aliceSawWriting.Task.WaitAsync(TestTimeout);
            Assert.Equal(bobId, writing.Sender);
            Assert.True(writing.IsWriting);

            await bob.SendAsync(new ClientPrivate(aliceId, "Secret message")).WaitAsync(TestTimeout);
            var pm = await aliceGotPm.Task.WaitAsync(TestTimeout);
            Assert.Equal(bobId, pm.Sender);
            Assert.Equal("Secret message", pm.Message);

            // Alice sends ping and PM to offline user
            Guid offlineId = Guid.NewGuid();
            await alice.SendAsync(new ClientPing()).WaitAsync(TestTimeout);
            Assert.NotNull(await aliceGotPing.Task.WaitAsync(TestTimeout));

            await alice.SendAsync(new ClientPrivate(offlineId, "Are you there?")).WaitAsync(TestTimeout);
            var offlineErr = await aliceGotOfflineErr.Task.WaitAsync(TestTimeout);
            Assert.Equal(offlineId, offlineErr.Target);
            Assert.Equal(PrivateError.Offline, offlineErr.Code);

            // Bob disconnects -> Alice receives ServerParted
            await bob.DisconnectAsync().WaitAsync(TestTimeout);
            var parted = await aliceSawBobPart.Task.WaitAsync(TestTimeout);
            Assert.Equal(bobId, parted.Guid);
        }

        [Fact]
        public async Task ChatServer_FileSharing_UploadsServesViaHttpsAndDeduplicatesByHash() {
            // Mirrors ZorboChat.ShareFileAsync -> OnShareAccepted -> OnServerShare workflow
            Guid userId = Guid.NewGuid();
            var loggedIn = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var accepts = new Queue<TaskCompletionSource<ServerShareAccept>>();
            var shares = new Queue<TaskCompletionSource<ServerShareFile>>();

            TaskCompletionSource<ServerShareAccept> EnqueueAccept() {
                var tcs = new TaskCompletionSource<ServerShareAccept>(TaskCreationOptions.RunContinuationsAsynchronously);
                lock (accepts) accepts.Enqueue(tcs);
                return tcs;
            }
            TaskCompletionSource<ServerShareFile> EnqueueShare() {
                var tcs = new TaskCompletionSource<ServerShareFile>(TaskCreationOptions.RunContinuationsAsynchronously);
                lock (shares) shares.Enqueue(tcs);
                return tcs;
            }

            await using var client = new ClientChatClient {
                CertificateCallback = Certificates.SelfSignedValidationCallback
            };
            client.Received += (_, e) => {
                switch (e.MessageId) {
                    case MessageId.SERVER_USERLIST:
                        loggedIn.TrySetResult(true);
                        break;
                    case MessageId.SERVER_SHARE_ACCEPT:
                        lock (accepts) accepts.Dequeue().TrySetResult(e.MessageAs<ServerShareAccept>());
                        break;
                    case MessageId.SERVER_SHARE_ERROR:
                        break;
                    case MessageId.SERVER_SHARE_FILE:
                        lock (shares) shares.Dequeue().TrySetResult(e.MessageAs<ServerShareFile>());
                        break;
                }
                return Task.CompletedTask;
            };

            await client.ConnectAsync(IPAddress.IPv6Loopback, server.LocalEndPoint.Port).WaitAsync(TestTimeout);
            await client.SendAsync(new ClientProfile { Guid = userId, Username = "Uploader" }).WaitAsync(TestTimeout);
            await loggedIn.Task.WaitAsync(TestTimeout);

            // 1. Upload an image in two chunks
            byte[] imageBytes = [.. Enumerable.Range(0, 1024).Select(i => (byte)(i & 0xFF))];
            string fileHash = Convert.ToBase64String(SHA256.HashData(imageBytes));
            Guid token1 = Guid.NewGuid();

            var accept1Task = EnqueueAccept();
            var share1Task = EnqueueShare();

            await client.SendAsync(new ClientShareStart {
                Token = token1,
                MimeType = "image/png",
                FileSize = imageBytes.Length,
                FileHash = fileHash
            });

            var accept1 = await accept1Task.Task.WaitAsync(TestTimeout);
            Assert.Equal(token1, accept1.Token);
            Assert.Equal(ShareStatus.Accepted, accept1.Status);

            await client.SendAsync(new ClientShareChunk(token1, imageBytes.AsMemory(0, 512)));
            await client.SendAsync(new ClientShareChunk(token1, imageBytes.AsMemory(512, 512)));

            var shared1 = await share1Task.Task.WaitAsync(TestTimeout);
            Assert.Equal(userId, shared1.Sender);
            Assert.EndsWith(".png", shared1.Path);

            // Download the shared file over HTTPS and verify content matches byte-for-byte
            using var handler = new HttpClientHandler {
                ServerCertificateCustomValidationCallback = Certificates.SelfSignedValidationCallback
            };
            using var http = new HttpClient(handler);
            byte[] downloaded = await http.GetByteArrayAsync(
                $"https://[::1]:{server.LocalEndPoint.Port}/{shared1.Path}").WaitAsync(TestTimeout);
            Assert.Equal(imageBytes, downloaded);

            // 2. Re-sharing identical file hash returns AlreadyExists and broadcasts existing file
            var acceptDupTask = EnqueueAccept();
            var shareDupTask = EnqueueShare();
            await client.SendAsync(new ClientShareStart {
                Token = Guid.NewGuid(),
                MimeType = "image/png",
                FileSize = imageBytes.Length,
                FileHash = fileHash
            });
            Assert.Equal(ShareStatus.AlreadyExists, (await acceptDupTask.Task.WaitAsync(TestTimeout)).Status);
            Assert.Equal(shared1.Path, (await shareDupTask.Task.WaitAsync(TestTimeout)).Path);

            // 3. Unsupported non-image MIME type returns InvalidType
            var acceptBadType = EnqueueAccept();
            await client.SendAsync(new ClientShareStart {
                Token = Guid.NewGuid(),
                MimeType = "application/octet-stream",
                FileSize = 10,
                FileHash = "dummyhash"
            });
            Assert.Equal(ShareStatus.InvalidType, (await acceptBadType.Task.WaitAsync(TestTimeout)).Status);
        }

        [Fact]
        public async Task ChatClient_SendInvalidMessage_ThrowsValidationException() {
            await using var client = new ClientChatClient {
                CertificateCallback = Certificates.SelfSignedValidationCallback
            };
            await client.ConnectAsync(IPAddress.IPv6Loopback, server.LocalEndPoint.Port).WaitAsync(TestTimeout);

            // Empty Guid violates [GuidNotEmpty]
            Assert.Throws<ValidationException>(() => client.Send(new ClientProfile { Guid = Guid.Empty, Username = "ValidName" }));
            await Assert.ThrowsAsync<ValidationException>(
                async () => await client.SendAsync(new ClientPrivate(Guid.Empty, "hi")));
        }

        [Fact]
        public async Task ChatServer_Announce_ShareRestrictions_InvalidPendingMessages_AndSettingsPersistence_WorkCorrectly() {
            // 1. Non-login message on pending connection disconnects with PolicyViolation
            await using (var rawSocket = new ZorboSocket {
                IsSecureSocket = true,
                CertificateCallback = Certificates.SelfSignedValidationCallback
            }) {
                var dcTcs = new TaskCompletionSource<CloseStatus>(TaskCreationOptions.RunContinuationsAsynchronously);
                rawSocket.Disconnected += (_, e) => {
                    dcTcs.TrySetResult(e.Status);
                    return Task.CompletedTask;
                };
                await rawSocket.ConnectAsync(IPAddress.IPv6Loopback, server.LocalEndPoint.Port).WaitAsync(TestTimeout);
                rawSocket.BeginReceive();
                await rawSocket.SendAsync(new ClientPublic("Before login")).WaitAsync(TestTimeout);
                Assert.Equal(CloseStatus.PolicyViolation, await dcTcs.Task.WaitAsync(TestTimeout));
            }

            // 2. Invalid ClientProfile sent over raw socket receives ServerError and ProtocolError disconnect
            await using (var invalidLoginSocket = new ZorboSocket {
                IsSecureSocket = true,
                CertificateCallback = Certificates.SelfSignedValidationCallback
            }) {
                var errMsgTcs = new TaskCompletionSource<ServerError>(TaskCreationOptions.RunContinuationsAsynchronously);
                var dcTcs = new TaskCompletionSource<CloseStatus>(TaskCreationOptions.RunContinuationsAsynchronously);
                invalidLoginSocket.Received += (_, e) => {
                    if (e.Message is ServerError se)
                        errMsgTcs.TrySetResult(se);
                    return Task.CompletedTask;
                };
                invalidLoginSocket.Disconnected += (_, e) => {
                    dcTcs.TrySetResult(e.Status);
                    return Task.CompletedTask;
                };
                await invalidLoginSocket.ConnectAsync(IPAddress.IPv6Loopback, server.LocalEndPoint.Port).WaitAsync(TestTimeout);
                invalidLoginSocket.BeginReceive();
                await invalidLoginSocket.SendAsync(new ClientProfile { Guid = Guid.Empty, Username = "Bad" }).WaitAsync(TestTimeout);

                var srvErr = await errMsgTcs.Task.WaitAsync(TestTimeout);
                Assert.False(string.IsNullOrWhiteSpace(srvErr.Message));
                Assert.Equal(CloseStatus.ProtocolError, await dcTcs.Task.WaitAsync(TestTimeout));
            }

            // 3. Server.SendAsync predicate broadcast + share restrictions (InvalidFileSize & NotAllowed)
            var loggedIn = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var announceTcs = new TaskCompletionSource<ServerAnnounce>(TaskCreationOptions.RunContinuationsAsynchronously);
            var shareResponses = new Queue<TaskCompletionSource<ServerShareAccept>>();
            TaskCompletionSource<ServerShareAccept> ExpectShare() {
                var tcs = new TaskCompletionSource<ServerShareAccept>(TaskCreationOptions.RunContinuationsAsynchronously);
                lock (shareResponses) shareResponses.Enqueue(tcs);
                return tcs;
            }

            await using var client = new ClientChatClient {
                CertificateCallback = Certificates.SelfSignedValidationCallback
            };
            client.Received += (_, e) => {
                if (e.MessageId == MessageId.SERVER_USERLIST)
                    loggedIn.TrySetResult(true);
                else if (e.MessageId == MessageId.SERVER_ANNOUNCE)
                    announceTcs.TrySetResult(e.MessageAs<ServerAnnounce>());
                else if (e.MessageId == MessageId.SERVER_SHARE_ACCEPT)
                    lock (shareResponses) shareResponses.Dequeue().TrySetResult(e.MessageAs<ServerShareAccept>());
                return Task.CompletedTask;
            };

            await client.ConnectAsync(IPAddress.IPv6Loopback, server.LocalEndPoint.Port).WaitAsync(TestTimeout);
            await client.SendAsync(new ClientProfile { Guid = Guid.NewGuid(), Username = "Member" }).WaitAsync(TestTimeout);
            await loggedIn.Task.WaitAsync(TestTimeout);

            await server.SendAsync(_ => true, new ServerAnnounce { Message = "Server maintenance soon" });
            Assert.Equal("Server maintenance soon", (await announceTcs.Task.WaitAsync(TestTimeout)).Message);

            // Oversized file -> InvalidFileSize
            var tooBigTask = ExpectShare();
            await client.SendAsync(new ClientShareStart {
                Token = Guid.NewGuid(),
                MimeType = "image/jpeg",
                FileSize = long.MaxValue,
                FileHash = "abc"
            });
            Assert.Equal(ShareStatus.InvalidFileSize, (await tooBigTask.Task.WaitAsync(TestTimeout)).Status);

            // Sharing disabled -> NotAllowed
            server.Settings.Profile.Flags = SupportFlags.PRIVATE;
            var notAllowedTask = ExpectShare();
            await client.SendAsync(new ClientShareStart {
                Token = Guid.NewGuid(),
                MimeType = "image/png",
                FileSize = 10,
                FileHash = "abc"
            });
            Assert.Equal(ShareStatus.NotAllowed, (await notAllowedTask.Task.WaitAsync(TestTimeout)).Status);

            // Settings save & reload persistence
            server.Settings.Profile.Topic = "Persisted Topic";
            await server.SaveSettingsAsync();

            var reloadedServer = new ChatServer(directories);
            reloadedServer.LoadSettings();
            Assert.Equal("Persisted Topic", reloadedServer.Settings.Profile.Topic);
            Assert.Equal("ZorboTestServer", reloadedServer.Settings.Profile.Name);
        }
    }
}
