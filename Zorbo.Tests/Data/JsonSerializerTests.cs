using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using JsonSerializer = Zorbo.Data.JsonSerializer;

namespace Zorbo.Tests.Data
{
    public class JsonSerializerTests
    {
        public class JsonSample
        {
            public Guid Id { get; set; }
            public string Title { get; set; }
            public byte[] Data { get; set; }
            public DateTime CreatedAt { get; set; }
            public IPAddress Endpoint { get; set; }
            public List<int> Numbers { get; set; } = [];
            [JsonIgnore]
            public string Ignored { get; set; } = "DefaultIgnored";
        }

        [Fact]
        public void Options_AreConfiguredWithCamelCaseTrailingCommasAndCustomConverters() {
            Assert.NotNull(JsonSerializer.Options);
            Assert.True(JsonSerializer.Options.AllowTrailingCommas);
            Assert.Equal(JsonNamingPolicy.CamelCase, JsonSerializer.Options.PropertyNamingPolicy);
            Assert.True(JsonSerializer.Options.PropertyNameCaseInsensitive);
        }

        [Fact]
        public void SyncSerializeAndDeserialize_AllOverloads_RoundTrip() {
            var sample = new JsonSample {
                Id = Guid.NewGuid(),
                Title = "Zorbo JSON",
                Data = [10, 20, 30, 40],
                CreatedAt = new DateTime(2025, 7, 4, 15, 30, 0, DateTimeKind.Utc),
                Endpoint = IPAddress.Parse("10.0.0.5"),
                Numbers = [1, 2, 3],
                Ignored = "Modified"
            };

            // Generic & object string overloads
            string genericJson = JsonSerializer.Serialize(sample);
            string objectJson = JsonSerializer.Serialize((object)sample);
            Assert.Equal(genericJson, objectJson);
            Assert.Contains("\"title\"", genericJson);
            Assert.DoesNotContain("Modified", genericJson);

            var fromGenericStr = JsonSerializer.Deserialize<JsonSample>(genericJson);
            var fromTypeStr = (JsonSample)JsonSerializer.Deserialize(objectJson, typeof(JsonSample));

            // Generic & object stream overloads
            using var ms1 = new MemoryStream();
            JsonSerializer.Serialize(ms1, sample);
            ms1.Position = 0;
            var fromGenericStream = JsonSerializer.Deserialize<JsonSample>(ms1);

            using var ms2 = new MemoryStream();
            JsonSerializer.Serialize(ms2, (object)sample);
            ms2.Position = 0;
            var fromTypeStream = (JsonSample)JsonSerializer.Deserialize(ms2, typeof(JsonSample));

            foreach (var result in new[] { fromGenericStr, fromTypeStr, fromGenericStream, fromTypeStream }) {
                Assert.Equal(sample.Id, result.Id);
                Assert.Equal(sample.Title, result.Title);
                Assert.Equal(sample.Data, result.Data);
                Assert.Equal(sample.CreatedAt, result.CreatedAt.ToUniversalTime());
                Assert.Equal(sample.Endpoint, result.Endpoint);
                Assert.Equal(sample.Numbers, result.Numbers);
                Assert.Equal("DefaultIgnored", result.Ignored);
            }

            // Trailing comma support
            var fromTrailing = JsonSerializer.Deserialize<JsonSample>("{\"title\": \"Trailing\", \"numbers\": [7, 8,],}");
            Assert.Equal("Trailing", fromTrailing.Title);
            Assert.Equal([7, 8], fromTrailing.Numbers);
        }

        [Fact]
        public async Task AsyncSerializeAndDeserialize_AllOverloads_RoundTrip() {
            var sample = new JsonSample {
                Id = Guid.NewGuid(),
                Title = "Async JSON",
                Data = [0xDE, 0xAD, 0xBE, 0xEF],
                CreatedAt = new DateTime(2025, 12, 31, 23, 59, 59, DateTimeKind.Utc),
                Endpoint = IPAddress.IPv6Loopback,
                Numbers = [42, 99]
            };

            string genericJson = await JsonSerializer.SerializeAsync(sample);
            string objectJson = await JsonSerializer.SerializeAsync((object)sample);
            Assert.Equal(genericJson, objectJson);

            var r1 = await JsonSerializer.DeserializeAsync<JsonSample>(genericJson);
            var r2 = (JsonSample)await JsonSerializer.DeserializeAsync(objectJson, typeof(JsonSample));

            using var ms1 = new MemoryStream();
            await JsonSerializer.SerializeAsync(ms1, sample);
            ms1.Position = 0;
            var r3 = await JsonSerializer.DeserializeAsync<JsonSample>(ms1);

            using var ms2 = new MemoryStream();
            await JsonSerializer.SerializeAsync(ms2, (object)sample);
            ms2.Position = 0;
            var r4 = (JsonSample)await JsonSerializer.DeserializeAsync(ms2, typeof(JsonSample));

            foreach (var r in new[] { r1, r2, r3, r4 }) {
                Assert.Equal(sample.Id, r.Id);
                Assert.Equal(sample.Title, r.Title);
                Assert.Equal(sample.Data, r.Data);
                Assert.Equal(sample.CreatedAt, r.CreatedAt.ToUniversalTime());
                Assert.Equal(sample.Endpoint, r.Endpoint);
                Assert.Equal(sample.Numbers, r.Numbers);
            }
        }
    }
}
