using Zorbo.Data;
using Zorbo.Net;

namespace Zorbo
{
    public static class Persistence
    {
        public static T Load<T>(string filename) where T : new() {
            return Load<T>(filename, MessageType.Text);
        }

        public static T Load<T>(string filename, MessageType type) where T : new() {
            if (!File.Exists(filename))
                return new T();
            using var stream = new FileStream(filename, FileMode.Open, FileAccess.Read, FileShare.Read, 8192, true);
            if (type == MessageType.Text)
                return JsonSerializer.Deserialize<T>(stream);
            else
                return BinarySerializer.Deserialize<T>(stream);
        }

        public static Task<T> LoadAsync<T>(string filename) where T : new() {
            return LoadAsync<T>(filename, MessageType.Text);
        }

        public static async Task<T> LoadAsync<T>(string filename, MessageType type) where T : new() {
            if (!File.Exists(filename))
                return new T();
            using var stream = new FileStream(filename, FileMode.Open, FileAccess.Read, FileShare.Read, 8192, true);
            if (type == MessageType.Text)
                return await JsonSerializer.DeserializeAsync<T>(stream);
            else
                return await BinarySerializer.DeserializeAsync<T>(stream);
        }

        public static void Save<T>(T model, string filename) where T : new() {
            Save(model, filename, MessageType.Text);
        }

        public static void Save<T>(T model, string filename, MessageType type) where T : new() {
            using var stream = new FileStream(filename, FileMode.Create, FileAccess.Write, FileShare.None, 8192, true);
            if (type == MessageType.Text)
                JsonSerializer.Serialize(stream, model);
            else
                BinarySerializer.Serialize(stream, model);
            stream.Flush();
        }

        public static Task SaveAsync<T>(T model, string filename) where T : new() {
            return SaveAsync(model, filename, MessageType.Text);
        }

        public static async Task SaveAsync<T>(T model, string filename, MessageType type) where T : new() {
            using var stream = new FileStream(filename, FileMode.Create, FileAccess.Write, FileShare.None, 8192, true);
            if (type == MessageType.Text)
                await JsonSerializer.SerializeAsync(stream, model);
            else
                await BinarySerializer.SerializeAsync(stream, model);
            await stream.FlushAsync();
        }
    }
}
