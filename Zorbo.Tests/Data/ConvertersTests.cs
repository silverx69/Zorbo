using System.Net;
using System.Text;
using System.Text.Json;
using Zorbo.Chat;
using Zorbo.Chat.Converters;
using Zorbo.Chat.Messages;
using Zorbo.Data;
using Zorbo.Data.Converters;

namespace Zorbo.Tests.Data
{
    public class ConvertersTests
    {
        [Fact]
        public async Task BinaryGuidConverter_SyncAndAsync_RoundTrips() {
            var converter = new BinaryGuidConverter();
            Assert.Equal(typeof(BinaryGuidConverter), converter.Type);
            Assert.True(converter.CanConvert(typeof(Guid)));
            Assert.False(converter.CanConvert(typeof(string)));

            Guid g1 = Guid.NewGuid();
            Guid g2 = Guid.Empty;

            using var writer = new ZBinaryWriter();
            converter.Write(writer, g1);
            await converter.WriteAsync(writer, g2);

            using var reader = new ZBinaryReader(writer.ToArray());
            Assert.Equal(g1, converter.Read(reader));
            Assert.Equal(g2, await converter.ReadAsync(reader));
        }

        [Fact]
        public async Task BinaryIPAddressConverter_HandlesNullIPv4AndIPv6_SyncAndAsync() {
            var converter = new BinaryIPAddressConverter();
            Assert.True(converter.CanConvert(typeof(IPAddress)));
            Assert.False(converter.CanConvert(typeof(IPEndPoint)));

            var ipv4 = IPAddress.Parse("10.20.30.40");
            var ipv6 = IPAddress.Parse("2001:db8::1");

            using var writer = new ZBinaryWriter();
            converter.Write(writer, null);
            converter.Write(writer, ipv4);
            converter.Write(writer, ipv6);
            await converter.WriteAsync(writer, null);
            await converter.WriteAsync(writer, ipv4);
            await converter.WriteAsync(writer, ipv6);

            using var reader = new ZBinaryReader(writer.ToArray());
            Assert.Null(converter.Read(reader));
            Assert.Equal(ipv4, converter.Read(reader));
            Assert.Equal(ipv6, converter.Read(reader));
            Assert.Null(await converter.ReadAsync(reader));
            Assert.Equal(ipv4, await converter.ReadAsync(reader));
            Assert.Equal(ipv6, await converter.ReadAsync(reader));
        }

        [Fact]
        public async Task BinaryDateTimeConverter_RoundTripsUtcAndLocalInstants_SyncAndAsync() {
            var converter = new BinaryDateTimeConverter();
            Assert.True(converter.CanConvert(typeof(DateTime)));

            var utc = new DateTime(2025, 6, 15, 12, 30, 45, DateTimeKind.Utc);
            var local = new DateTime(2025, 1, 2, 8, 15, 0, DateTimeKind.Local);

            using var writer = new ZBinaryWriter();
            converter.Write(writer, utc);
            await converter.WriteAsync(writer, local);

            using var reader = new ZBinaryReader(writer.ToArray());
            DateTime readUtc = converter.Read(reader);
            DateTime readLocal = await converter.ReadAsync(reader);

            Assert.Equal(DateTimeKind.Local, readUtc.Kind);
            Assert.Equal(utc, readUtc.ToUniversalTime());
            Assert.Equal(DateTimeKind.Local, readLocal.Kind);
            Assert.Equal(local.ToUniversalTime(), readLocal.ToUniversalTime());
        }

        [Fact]
        public async Task HashlinkServerConverter_RoundTripsSyncAndAsync() {
            var converter = new HashlinkServerConverter();
            Assert.True(converter.CanConvert(typeof(ServerDetails)));

            var original = new ServerDetails() {
                Profile = new ServerProfile() {
                    Name = "Zorbo Lounge",
                    Language = Language.French,
                    Topic = "NotSerializedByHashlinkConverter"
                },
                HostName = "chat.zorbo.example",
                HostPort = 12345
            };

            using var writer = new ZBinaryWriter();
            converter.Write(writer, original);
            await converter.WriteAsync(writer, original);

            using var reader = new ZBinaryReader(writer.ToArray());
            var readSync = converter.Read(reader);
            var readAsync = await converter.ReadAsync(reader);

            foreach (var result in new[] { readSync, readAsync }) {
                Assert.Equal("Zorbo Lounge", result.Profile.Name);
                Assert.Equal(Language.French, result.Profile.Language);
                Assert.Equal("chat.zorbo.example", result.HostName);
                Assert.Equal((ushort)12345, result.HostPort);
            }
        }

        [Fact]
        public void JsonByteArrayConverter_HandlesValidEmptyAndInvalidBase64() {
            var opts = new JsonSerializerOptions { Converters = { new JsonByteArrayConverter() } };

            byte[] sample = [1, 2, 3, 254, 255];
            string json = System.Text.Json.JsonSerializer.Serialize(sample, opts);
            Assert.Equal($"\"{Convert.ToBase64String(sample)}\"", json);
            Assert.Equal(sample, System.Text.Json.JsonSerializer.Deserialize<byte[]>(json, opts));

            Assert.Empty(System.Text.Json.JsonSerializer.Deserialize<byte[]>("\"\"", opts));
            Assert.Null(System.Text.Json.JsonSerializer.Deserialize<byte[]>("\"not-base64!\"", opts));
        }

        [Fact]
        public void JsonDateTimeConverter_HandlesTicksAndIsoStringsAndInvalidStrings() {
            var opts = new JsonSerializerOptions { Converters = { new JsonDateTimeConverter() } };

            var utc = new DateTime(2025, 3, 10, 18, 45, 30, DateTimeKind.Utc);
            string jsonUtc = System.Text.Json.JsonSerializer.Serialize(utc, opts);
            Assert.Equal(utc.Ticks.ToString(), jsonUtc);

            DateTime fromTicks = System.Text.Json.JsonSerializer.Deserialize<DateTime>(jsonUtc, opts);
            Assert.Equal(DateTimeKind.Local, fromTicks.Kind);
            Assert.Equal(utc, fromTicks.ToUniversalTime());

            var local = utc.ToLocalTime();
            string jsonLocal = System.Text.Json.JsonSerializer.Serialize(local, opts);
            Assert.Equal(utc.Ticks.ToString(), jsonLocal);

            DateTime fromIso = System.Text.Json.JsonSerializer.Deserialize<DateTime>("\"2025-03-10T18:45:30Z\"", opts);
            Assert.Equal(utc, fromIso.ToUniversalTime());

            DateTime fromInvalid = System.Text.Json.JsonSerializer.Deserialize<DateTime>("\"not-a-date\"", opts);
            Assert.Equal(default, fromInvalid);
        }

        [Fact]
        public void JsonIPAddressConverter_HandlesValidNullInvalidAndNonStringTokens() {
            var opts = new JsonSerializerOptions { Converters = { new JsonIPAddressConverter() } };

            var ipv4 = IPAddress.Parse("192.168.0.10");
            var ipv6 = IPAddress.IPv6Loopback;

            Assert.Equal("\"192.168.0.10\"", System.Text.Json.JsonSerializer.Serialize(ipv4, opts));
            Assert.Equal(ipv4, System.Text.Json.JsonSerializer.Deserialize<IPAddress>("\"192.168.0.10\"", opts));
            Assert.Equal(ipv6, System.Text.Json.JsonSerializer.Deserialize<IPAddress>("\"::1\"", opts));

            // Invalid string and non-string tokens fall back to IPAddress.Any
            Assert.Equal(IPAddress.Any, System.Text.Json.JsonSerializer.Deserialize<IPAddress>("\"invalid-ip\"", opts));
            Assert.Equal(IPAddress.Any, System.Text.Json.JsonSerializer.Deserialize<IPAddress>("12345", opts));

            // Direct Write with null emits "0.0.0.0"
            using var ms = new MemoryStream();
            using (var writer = new Utf8JsonWriter(ms))
                new JsonIPAddressConverter().Write(writer, null, opts);
            Assert.Equal("\"0.0.0.0\"", Encoding.UTF8.GetString(ms.ToArray()));
        }
    }
}
