using Zorbo.Data;

namespace Zorbo.Chat
{
    public enum HashlinkType : byte
    {
        Chatroom
    }

    public sealed class Hashlink<T>
    {
        public T Data { get; set; }
        public HashlinkType Type { get; set; }

        internal Hashlink() { }

        public Hashlink(HashlinkType type, T data) {
            ArgumentNullException.ThrowIfNull(data, nameof(data));
            Type = type;
            Data = data;
        }
    }

    public static class Hashlinks
    {
        static readonly byte[] PREFIX = new byte[20];

        public static Hashlink<T> DecodeHash<T>(string hashlink, params BinaryConverter[] converters) where T : new() {
            ArgumentException.ThrowIfNullOrWhiteSpace(hashlink, nameof(hashlink));
            return Read<T>(hashlink.FromBase64URIString(), converters);
        }

        public static Hashlink<T> Read<T>(byte[] value, params BinaryConverter[] converters) where T : new() {
            ArgumentNullException.ThrowIfNull(value, nameof(value));
            using var stream = new MemoryStream(value);
            return Read<T>(stream, converters);
        }

        public static Hashlink<T> Read<T>(Stream stream, params BinaryConverter[] converters) where T : new() {
            ArgumentNullException.ThrowIfNull(stream, nameof(stream));
            using var reader = new ZBinaryReader(stream, true);
            return Read<T>(reader, converters);
        }

        public static Hashlink<T> Read<T>(ZBinaryReader reader, params BinaryConverter[] converters) where T : new() {
            ArgumentNullException.ThrowIfNull(reader, nameof(reader));
            byte[] data = D67(reader.ToArray(), 24567);

            using var reader2 = new ZBinaryReader();
            Zlib.Decompress(reader2.BaseStream, data);

            reader2.Position = 0;

            return new Hashlink<T>() {
                Type = (HashlinkType)reader2.ReadByte(),
                Data = BinarySerializer.Deserialize<T>(reader2, converters)
            };
        }

        public static string EncodeHash<T>(HashlinkType type, T value, params BinaryConverter[] converters) {
            ArgumentNullException.ThrowIfNull(value, nameof(value));
            return Write(type, value, converters).ToBase64URIString();
        }

        public static string EncodeHash<T>(Hashlink<T> hashlink, params BinaryConverter[] converters) {
            return Write(hashlink, converters).ToBase64URIString();
        }

        public static byte[] Write<T>(HashlinkType type, T value, params BinaryConverter[] converters) {
            ArgumentNullException.ThrowIfNull(value, nameof(value));
            return Write(new Hashlink<T>(type, value), converters);
        }

        public static byte[] Write<T>(Hashlink<T> hashlink, params BinaryConverter[] converters) {
            using var stream = new MemoryStream();
            Write(stream, hashlink, converters);
            return stream.ToArray();
        }

        public static void Write<T>(Stream stream, Hashlink<T> hashlink, params BinaryConverter[] converters) {
            ArgumentNullException.ThrowIfNull(stream, nameof(stream));
            using var writer = new ZBinaryWriter(stream, true);
            Write(writer, hashlink, converters);
        }

        public static void Write<T>(ZBinaryWriter writer, Hashlink<T> hashlink, params BinaryConverter[] converters) {
            ArgumentNullException.ThrowIfNull(writer, nameof(writer));
            ArgumentNullException.ThrowIfNull(hashlink, nameof(hashlink));

            using var writer2 = new ZBinaryWriter();

            writer2.Write((byte)hashlink.Type);
            BinarySerializer.Serialize(writer2, hashlink.Data, converters);

            writer2.Position = 0;
            writer2.BaseStream.Compress();
            
            writer.Write(E67(writer2.ToArray(), 24567));
        }

        private static byte[] D67(byte[] data, int b) {
            for (int i = 0; i < data.Length; i++) {
                byte curr = data[i];
                data[i] = (byte)((curr ^ (b >> 8)) & 255);
                b = ((b + curr) * 23219 + 36126) & 65535;
            }
            return data;
        }

        private static byte[] E67(byte[] data, int b) {
            for (int i = 0; i < data.Length; i++) {
                data[i] = (byte)((data[i] ^ (b >> 8)) & 255);
                b = ((data[i] + b) * 23219 + 36126) & 65535;
            }
            return data;
        }
    }
}