using System.Net;
using Zorbo.Net;

namespace Zorbo.Tests.Core
{
    public class PersistenceTests : IDisposable
    {
        private readonly string tempDir;

        public class SampleSettings
        {
            public string Username { get; set; } = "DefaultUser";
            public int Port { get; set; } = 9999;
            public bool Enabled { get; set; } = true;
            public IPAddress Address { get; set; } = IPAddress.Loopback;
            public List<string> Tags { get; set; } = [];
        }

        public PersistenceTests() {
            tempDir = Path.Combine(Path.GetTempPath(), "ZorboPersistenceTests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);
        }

        public void Dispose() {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, true);
        }

        [Theory]
        [InlineData(MessageType.Text)]
        [InlineData(MessageType.Binary)]
        public void Load_MissingFile_ReturnsDefaultInstance(MessageType type) {
            string path = Path.Combine(tempDir, $"missing_{type}.dat");

            var loaded = Persistence.Load<SampleSettings>(path, type);

            Assert.NotNull(loaded);
            Assert.Equal("DefaultUser", loaded.Username);
            Assert.Equal(9999, loaded.Port);
            Assert.True(loaded.Enabled);
        }

        [Theory]
        [InlineData(MessageType.Text)]
        [InlineData(MessageType.Binary)]
        public async Task LoadAsync_MissingFile_ReturnsDefaultInstance(MessageType type) {
            string path = Path.Combine(tempDir, $"missing_async_{type}.dat");

            var loaded = await Persistence.LoadAsync<SampleSettings>(path, type);

            Assert.NotNull(loaded);
            Assert.Equal("DefaultUser", loaded.Username);
            Assert.Equal(9999, loaded.Port);
        }

        [Fact]
        public void SaveAndLoad_DefaultOverload_UsesJsonTextFormat() {
            string path = Path.Combine(tempDir, "settings.json");
            var original = new SampleSettings() {
                Username = "Alice",
                Port = 12345,
                Enabled = false,
                Address = IPAddress.Parse("192.168.1.50"),
                Tags = ["alpha", "beta"]
            };

            Persistence.Save(original, path);

            string rawJson = File.ReadAllText(path);
            Assert.Contains("\"username\"", rawJson);
            Assert.Contains("Alice", rawJson);

            var loaded = Persistence.Load<SampleSettings>(path);
            Assert.Equal("Alice", loaded.Username);
            Assert.Equal(12345, loaded.Port);
            Assert.False(loaded.Enabled);
            Assert.Equal(IPAddress.Parse("192.168.1.50"), loaded.Address);
            Assert.Equal(["alpha", "beta"], loaded.Tags);
        }

        [Fact]
        public void SaveAndLoad_BinaryFormat_RoundTripsAndOverwritesCleanly() {
            string path = Path.Combine(tempDir, "settings.bin");
            var first = new SampleSettings() {
                Username = "VeryLongInitialUsernameToTestFileTruncation",
                Port = 5000,
                Enabled = true,
                Address = IPAddress.IPv6Loopback,
                Tags = ["one", "two", "three"]
            };
            var second = new SampleSettings() {
                Username = "Bob",
                Port = 6000,
                Enabled = false,
                Address = IPAddress.Loopback,
                Tags = ["x"]
            };

            Persistence.Save(first, path, MessageType.Binary);
            long firstLen = new FileInfo(path).Length;

            Persistence.Save(second, path, MessageType.Binary);
            long secondLen = new FileInfo(path).Length;
            Assert.True(secondLen < firstLen);

            var loaded = Persistence.Load<SampleSettings>(path, MessageType.Binary);
            Assert.Equal("Bob", loaded.Username);
            Assert.Equal(6000, loaded.Port);
            Assert.False(loaded.Enabled);
            Assert.Equal(IPAddress.Loopback, loaded.Address);
            Assert.Equal(["x"], loaded.Tags);
        }

        [Theory]
        [InlineData(MessageType.Text)]
        [InlineData(MessageType.Binary)]
        public async Task SaveAsyncAndLoadAsync_RoundTrips(MessageType type) {
            string path = Path.Combine(tempDir, $"async_{type}.dat");
            var model = new SampleSettings() {
                Username = "AsyncUser",
                Port = 8080,
                Enabled = false,
                Address = IPAddress.IPv6Loopback,
                Tags = ["z1", "z2"]
            };

            if (type == MessageType.Text) {
                await Persistence.SaveAsync(model, path);
                var loadedDefault = await Persistence.LoadAsync<SampleSettings>(path);
                Assert.Equal("AsyncUser", loadedDefault.Username);
                Assert.Equal(8080, loadedDefault.Port);
            }

            await Persistence.SaveAsync(model, path, type);
            var loaded = await Persistence.LoadAsync<SampleSettings>(path, type);

            Assert.Equal("AsyncUser", loaded.Username);
            Assert.Equal(8080, loaded.Port);
            Assert.False(loaded.Enabled);
            Assert.Equal(IPAddress.IPv6Loopback, loaded.Address);
            Assert.Equal(["z1", "z2"], loaded.Tags);
        }
    }
}
