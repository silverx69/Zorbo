using System.Text;
using System.Text.Json;
using Zorbo.Data.Converters;

namespace Zorbo.Data
{
    using Json = System.Text.Json.JsonSerializer;
    /// <summary>
    /// A simple System.Text.Json wrapper api with some useful default options.
    /// </summary>
    public static class JsonSerializer
    {
        public static readonly JsonSerializerOptions Options;

        static JsonSerializer() {
            Options = new JsonSerializerOptions(JsonSerializerDefaults.Web) {
#if DEBUG
                WriteIndented = true,
#endif
                AllowTrailingCommas = true,
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
                Converters = {
                    new JsonByteArrayConverter(),
                    new JsonDateTimeConverter(),
                    new JsonIPAddressConverter(),
                    new JsonSecureStringConverter()
                }
            };
        }

        public static string Serialize(object obj) {
            return Json.Serialize(obj, obj.GetType(), Options);
        }

        public static void Serialize(Stream utf8json, object obj) {
            Json.Serialize(utf8json, obj, obj.GetType(), Options);
        }

        public static string Serialize<T>(T obj) {
            return Json.Serialize(obj, Options);
        }

        public static void Serialize<T>(Stream utf8json, T obj) {
            Json.Serialize(utf8json, obj, Options);
        }

        public static Task<string> SerializeAsync(object obj, CancellationToken cancellationToken = default) {
            return SerializeAsync<object>(obj, cancellationToken);
        }

        public static Task SerializeAsync(Stream utf8json, object obj, CancellationToken cancellationToken = default) {
            return SerializeAsync<object>(utf8json, obj, cancellationToken);
        }

        public static async Task<string> SerializeAsync<T>(T obj, CancellationToken cancellationToken = default) {
            using var stream = new MemoryStream();
            using var reader = new StreamReader(stream, Encoding.UTF8);

            await Json.SerializeAsync(stream, obj, Options, cancellationToken);

            stream.Position = 0;
            return await reader.ReadToEndAsync(cancellationToken);
        }

        public static async Task SerializeAsync<T>(Stream utf8json, T obj, CancellationToken cancellationToken = default) {
            await Json.SerializeAsync(utf8json, obj, Options, cancellationToken);
        }

        public static object Deserialize(string input, Type type) {
            return Json.Deserialize(input, type, Options);
        }

        public static object Deserialize(Stream utf8json, Type type) {
            return Json.Deserialize(utf8json, type, Options);
        }

        public static T Deserialize<T>(string input) {
            return Json.Deserialize<T>(input, Options);
        }

        public static T Deserialize<T>(Stream utf8json) {
            return Json.Deserialize<T>(utf8json, Options);
        }

        public static async Task<object> DeserializeAsync(string input, Type type, CancellationToken cancellationToken = default) {
            using var stream = new MemoryStream();
            using var writer = new StreamWriter(stream, Encoding.UTF8);

            await writer.WriteAsync(input.AsMemory(), cancellationToken);
            await writer.FlushAsync(cancellationToken);

            stream.Position = 0;
            return await Json.DeserializeAsync(stream, type, Options, cancellationToken);
        }

        public static async Task<object> DeserializeAsync(Stream utf8json, Type type, CancellationToken cancellationToken = default) {
            return await Json.DeserializeAsync(utf8json, type, Options, cancellationToken);
        }

        public static async Task<T> DeserializeAsync<T>(string input, CancellationToken cancellationToken = default) {
            using var stream = new MemoryStream();
            using var writer = new StreamWriter(stream, Encoding.UTF8);

            await writer.WriteAsync(input.AsMemory(), cancellationToken);
            await writer.FlushAsync(cancellationToken);

            stream.Position = 0;
            return await Json.DeserializeAsync<T>(stream, Options, cancellationToken);
        }

        public static async Task<T> DeserializeAsync<T>(Stream utf8json, CancellationToken cancellationToken = default) {
            return await Json.DeserializeAsync<T>(utf8json, Options, cancellationToken);
        }
    }
}
