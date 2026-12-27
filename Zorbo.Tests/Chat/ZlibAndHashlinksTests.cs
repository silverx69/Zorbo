using System.Text;
using Zorbo.Chat;
using Zorbo.Chat.Converters;
using Zorbo.Chat.Messages;
using Zorbo.Data;

namespace Zorbo.Tests.Chat
{
    public class ZlibAndHashlinksTests
    {
        [Fact]
        public void Zlib_SyncOverloads_CompressAndDecompressRoundTrip() {
            byte[] original = Encoding.UTF8.GetBytes(string.Concat(Enumerable.Repeat("Zorbo chat compression test! ", 100)));

            // byte[] overload
            byte[] compressed = Zlib.Compress(original);
            Assert.True(compressed.Length < original.Length);
            byte[] decompressed = Zlib.Decompress(compressed);
            Assert.Equal(original, decompressed);

            // Stream-to-Stream overload (leaves streams open)
            using var inStream = new MemoryStream(original);
            using var compStream = new MemoryStream();
            Zlib.Compress(compStream, inStream);
            Assert.True(compStream.CanRead);

            compStream.Position = 0;
            using var outStream = new MemoryStream();
            Zlib.Decompress(outStream, compStream);
            Assert.Equal(original, outStream.ToArray());

            // In-place extension method overload
            using var inPlace = new MemoryStream();
            inPlace.Write(original);
            inPlace.Position = 0;
            inPlace.Compress();
            Assert.True(inPlace.Length < original.Length);

            inPlace.Position = 0;
            inPlace.Decompress();
            Assert.Equal(original, inPlace.ToArray());
        }

        [Fact]
        public async Task Zlib_AsyncOverloads_CompressAndDecompressRoundTrip_AndMatchSync() {
            byte[] original = Encoding.UTF8.GetBytes(string.Concat(Enumerable.Repeat("Async Zlib payload 1234567890 | ", 80)));

            byte[] compressed = await Zlib.CompressAsync(original);
            Assert.Equal(Zlib.Compress(original), compressed);

            byte[] decompressed = await Zlib.DecompressAsync(compressed);
            Assert.Equal(original, decompressed);

            // In-place async extension
            using var inPlace = new MemoryStream();
            await inPlace.WriteAsync(original);
            inPlace.Position = 0;
            await inPlace.CompressAsync();

            inPlace.Position = 0;
            await inPlace.DecompressAsync();
            Assert.Equal(original, inPlace.ToArray());

            // Empty payload
            byte[] emptyComp = await Zlib.CompressAsync([]);
            Assert.Empty(await Zlib.DecompressAsync(emptyComp));
        }

        [Fact]
        public async Task Zlib_InPlace_ReadOnlyStream_ThrowsInvalidOperationException() {
            using var readOnly = new MemoryStream([1, 2, 3], writable: false);

            Assert.Throws<InvalidOperationException>(() => readOnly.Compress());
            Assert.Throws<InvalidOperationException>(() => readOnly.Decompress());
            await Assert.ThrowsAsync<InvalidOperationException>(async () => await readOnly.CompressAsync());
            await Assert.ThrowsAsync<InvalidOperationException>(async () => await readOnly.DecompressAsync());
        }

        [Fact]
        public void Hashlinks_EncodeAndDecode_WithHashlinkServerConverter_MatchesUiUsage() {
            // Mirrors Zorbo.UI.Client.Shared.Services.ServerHashlinks real-world usage
            var converter = new HashlinkServerConverter();
            var server = new ServerDetails {
                Profile = new ServerProfile {
                    Name = "Zorbo Official Room",
                    Language = Language.English
                },
                HostName = "chat.zorbo.org",
                HostPort = 9999
            };

            string hash1 = Hashlinks.EncodeHash(new Hashlink<ServerDetails>(HashlinkType.Chatroom, server), converter);
            string hash2 = Hashlinks.EncodeHash(HashlinkType.Chatroom, server, converter);

            Assert.False(string.IsNullOrWhiteSpace(hash1));
            Assert.Equal(hash1, hash2);
            Assert.DoesNotContain("=", hash1);
            Assert.DoesNotContain("+", hash1);
            Assert.DoesNotContain("/", hash1);

            var decoded = Hashlinks.DecodeHash<ServerDetails>(hash1, converter);
            Assert.Equal(HashlinkType.Chatroom, decoded.Type);
            Assert.NotNull(decoded.Data);
            Assert.Equal("Zorbo Official Room", decoded.Data.Profile.Name);
            Assert.Equal(Language.English, decoded.Data.Profile.Language);
            Assert.Equal("chat.zorbo.org", decoded.Data.HostName);
            Assert.Equal((ushort)9999, decoded.Data.HostPort);
        }

        [Fact]
        public void Hashlinks_ByteStreamAndReaderWriterOverloads_AndNullGuards_WorkCorrectly() {
            var message = new ClientPublic("Welcome to Zorbo!");

            byte[] rawBytes = Hashlinks.Write(HashlinkType.Chatroom, message);
            var fromBytes = Hashlinks.Read<ClientPublic>(rawBytes);
            Assert.Equal(HashlinkType.Chatroom, fromBytes.Type);
            Assert.Equal("Welcome to Zorbo!", fromBytes.Data.Message);

            using var ms = new MemoryStream();
            Hashlinks.Write(ms, new Hashlink<ClientPublic>(HashlinkType.Chatroom, message));
            ms.Position = 0;
            var fromStream = Hashlinks.Read<ClientPublic>(ms);
            Assert.Equal("Welcome to Zorbo!", fromStream.Data.Message);

            Assert.Throws<ArgumentNullException>(() => new Hashlink<ClientPublic>(HashlinkType.Chatroom, null));
            Assert.Throws<ArgumentNullException>(() => Hashlinks.DecodeHash<ClientPublic>(null));
            Assert.Throws<ArgumentException>(() => Hashlinks.DecodeHash<ClientPublic>("   "));
            Assert.Throws<ArgumentNullException>(() => Hashlinks.Read<ClientPublic>((byte[])null));
            Assert.Throws<ArgumentNullException>(() => Hashlinks.Read<ClientPublic>((Stream)null));
            Assert.Throws<ArgumentNullException>(() => Hashlinks.Read<ClientPublic>((ZBinaryReader)null));
            Assert.Throws<ArgumentNullException>(() => Hashlinks.EncodeHash<ClientPublic>(HashlinkType.Chatroom, null));
            Assert.Throws<ArgumentNullException>(() => Hashlinks.Write<ClientPublic>(HashlinkType.Chatroom, null));
            Assert.Throws<ArgumentNullException>(() => Hashlinks.Write<ClientPublic>((Stream)null, new Hashlink<ClientPublic>(HashlinkType.Chatroom, message)));
            Assert.Throws<ArgumentNullException>(() => Hashlinks.Write<ClientPublic>(new ZBinaryWriter(), null));
        }
    }
}
