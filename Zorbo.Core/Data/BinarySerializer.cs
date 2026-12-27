using System.Collections;
using System.Reflection;
using Zorbo.Data.Converters;

namespace Zorbo.Data
{
    [AttributeUsage(AttributeTargets.Property)]
    public class BinaryIgnoreAttribute : Attribute { }

    public static class BinarySerializer
    {
        static readonly Type ByteType = typeof(byte);

        static readonly BinaryConverter[] defaultConverters = [
                new BinaryDateTimeConverter(),
                new BinaryGuidConverter(),
                new BinaryIPAddressConverter(),
                new BinarySecureStringConverter()
            ];

        static readonly Lock dictionaryLock = new();
        static readonly Dictionary<Type, ReflectedType> knownTypes = [];

        public static byte[] Serialize(object value, params BinaryConverter[] converters) {
            using var stream = new MemoryStream();
            Serialize(stream, value, converters);
            return stream.ToArray();
        }

        public static void Serialize(Stream stream, object value, params BinaryConverter[] converters) {
            using var writer = new ZBinaryWriter(stream, true);
            Serialize(writer, value, converters);
        }

        public static void Serialize(ZBinaryWriter writer, object value, params BinaryConverter[] converters) {
            ArgumentNullException.ThrowIfNull(value, nameof(value));
            Serialize(writer, value, value.GetType(), 0, converters);
        }

        public static byte[] Serialize<T>(T value, params BinaryConverter[] converters)
            where T : new() {
            using var stream = new MemoryStream();
            Serialize(stream, value, converters);
            return stream.ToArray();
        }

        public static void Serialize<T>(Stream stream, T value, params BinaryConverter[] converters)
            where T : new() {
            using var writer = new ZBinaryWriter(stream, true);
            Serialize(writer, value, converters);
        }

        public static void Serialize<T>(ZBinaryWriter writer, T value, params BinaryConverter[] converters)
            where T : new() {
            ArgumentNullException.ThrowIfNull(value, nameof(value));
            Serialize(writer, value, typeof(T), 0, converters);
        }

        public static Task<byte[]> SerializeAsync(object value, params BinaryConverter[] converters) {
            return SerializeAsync(value, converters, default);
        }

        public static Task<byte[]> SerializeAsync(object value, CancellationToken cancellationToken = default) {
            return SerializeAsync(value, [], cancellationToken);
        }

        public static async Task<byte[]> SerializeAsync(object value, BinaryConverter[] converters, CancellationToken cancellationToken = default) {
            using var stream = new MemoryStream();
            await SerializeAsync(stream, value, converters, cancellationToken);
            return stream.ToArray();
        }

        public static Task SerializeAsync(Stream stream, object value, params BinaryConverter[] converters) {
            return SerializeAsync(stream, value, converters, default);
        }

        public static Task SerializeAsync(Stream stream, object value, CancellationToken cancellationToken = default) {
            return SerializeAsync(stream, value, [], cancellationToken);
        }

        public static async Task SerializeAsync(Stream stream, object value, BinaryConverter[] converters, CancellationToken cancellationToken = default) {
            using var writer = new ZBinaryWriter(stream, true);
            await SerializeAsync(writer, value, converters, cancellationToken);
        }

        public static Task SerializeAsync(ZBinaryWriter writer, object value, params BinaryConverter[] converters) {
            return SerializeAsync(writer, value, converters, default);
        }

        public static Task SerializeAsync(ZBinaryWriter writer, object value, CancellationToken cancellationToken = default) {
            return SerializeAsync(writer, value, [], cancellationToken);
        }

        public static Task SerializeAsync(ZBinaryWriter writer, object value, BinaryConverter[] converters, CancellationToken cancellationToken = default) {
            ArgumentNullException.ThrowIfNull(value, nameof(value));
            return SerializeAsync(writer, value, value.GetType(), 0, converters, cancellationToken);
        }

        public static Task<byte[]> SerializeAsync<T>(T value, params BinaryConverter[] converters)
            where T : new() {
            return SerializeAsync(value, converters, default);
        }

        public static Task<byte[]> SerializeAsync<T>(T value, CancellationToken cancellationToken = default)
            where T : new() {
            return SerializeAsync(value, [], cancellationToken);
        }

        public static async Task<byte[]> SerializeAsync<T>(T value, BinaryConverter[] converters, CancellationToken cancellationToken = default)
            where T : new() {
            using var stream = new MemoryStream();
            await SerializeAsync(stream, value, converters, cancellationToken);
            return stream.ToArray();
        }

        public static Task SerializeAsync<T>(Stream stream, T value, params BinaryConverter[] converters)
            where T : new() {
            return SerializeAsync(stream, value, converters, default);
        }

        public static Task SerializeAsync<T>(Stream stream, T value, CancellationToken cancellationToken = default)
            where T : new() {
            return SerializeAsync(stream, value, [], cancellationToken);
        }

        public static async Task SerializeAsync<T>(Stream stream, T value, BinaryConverter[] converters, CancellationToken cancellationToken = default)
            where T : new() {
            using var writer = new ZBinaryWriter(stream, true);
            await SerializeAsync(writer, value, converters, cancellationToken);
        }

        public static Task SerializeAsync<T>(ZBinaryWriter writer, T value, params BinaryConverter[] converters)
            where T : new() {
            return SerializeAsync(writer, value, converters, default);
        }

        public static Task SerializeAsync<T>(ZBinaryWriter writer, T value, CancellationToken cancellationToken = default)
            where T : new() {
            return SerializeAsync(writer, value, [], cancellationToken);
        }

        public static Task SerializeAsync<T>(ZBinaryWriter writer, T value, BinaryConverter[] converters, CancellationToken cancellationToken = default)
            where T : new() {
            ArgumentNullException.ThrowIfNull(value, nameof(value));
            return SerializeAsync(writer, value, typeof(T), 0, converters, cancellationToken);
        }

        public static object Deserialize(byte[] data, Type type, params BinaryConverter[] converters) {
            return Deserialize(data, 0, data.Length, type, converters);
        }

        public static object Deserialize(byte[] data, int offset, int count, Type type, params BinaryConverter[] converters) {
            using var stream = new MemoryStream(data, offset, count);
            return Deserialize(stream, type, converters);
        }

        public static object Deserialize(Stream stream, Type type, params BinaryConverter[] converters) {
            using var reader = new ZBinaryReader(stream, true);
            return Deserialize(reader, type, converters);
        }

        public static object Deserialize(ZBinaryReader reader, Type type, params BinaryConverter[] converters) {
            return Deserialize(reader, type, 0, converters);
        }

        public static Task<object> DeserializeAsync(ZBinaryReader reader, Type type, params BinaryConverter[] converters) {
            return DeserializeAsync(reader, type, converters, default);
        }

        public static Task<object> DeserializeAsync(ZBinaryReader reader, Type type, CancellationToken cancellationToken = default) {
            return DeserializeAsync(reader, type, [], cancellationToken);
        }

        public static Task<object> DeserializeAsync(ZBinaryReader reader, Type type, BinaryConverter[] converters, CancellationToken cancellationToken = default) {
            return DeserializeAsync(reader, type, 0, converters, cancellationToken);
        }

        public static T Deserialize<T>(byte[] data, params BinaryConverter[] converters)
            where T : new() {
            return Deserialize<T>(data, 0, data.Length, converters);
        }

        public static T Deserialize<T>(byte[] data, int offset, int count, params BinaryConverter[] converters)
            where T : new() {
            using var stream = new MemoryStream(data, offset, count);
            return Deserialize<T>(stream, converters);
        }

        public static T Deserialize<T>(Stream stream, params BinaryConverter[] converters)
            where T : new() {
            using var reader = new ZBinaryReader(stream, true);
            return Deserialize<T>(reader, converters);
        }

        public static T Deserialize<T>(ZBinaryReader reader, params BinaryConverter[] converters)
            where T : new() {
            return Deserialize(reader, typeof(T), converters) is T result ? result : default;
        }

        public static Task<T> DeserializeAsync<T>(byte[] data, params BinaryConverter[] converters)
            where T : new() {
            return DeserializeAsync<T>(data, converters, default);
        }

        public static Task<T> DeserializeAsync<T>(byte[] data, CancellationToken cancellationToken = default)
            where T : new() {
            return DeserializeAsync<T>(data, [], cancellationToken);
        }

        public static Task<T> DeserializeAsync<T>(byte[] data, BinaryConverter[] converters, CancellationToken cancellationToken = default)
            where T : new() {
            return DeserializeAsync<T>(data, 0, data.Length, converters, cancellationToken);
        }

        public static Task<T> DeserializeAsync<T>(byte[] data, int offset, int count, params BinaryConverter[] converters)
            where T : new() {
            return DeserializeAsync<T>(data, offset, count, converters, default);
        }

        public static Task<T> DeserializeAsync<T>(byte[] data, int offset, int count, CancellationToken cancellationToken = default)
            where T : new() {
            return DeserializeAsync<T>(data, offset, count, [], cancellationToken);
        }

        public static async Task<T> DeserializeAsync<T>(byte[] data, int offset, int count, BinaryConverter[] converters, CancellationToken cancellationToken = default)
            where T : new() {
            using var stream = new MemoryStream(data, offset, count);
            return await DeserializeAsync<T>(stream, converters, cancellationToken);
        }

        public static Task<T> DeserializeAsync<T>(Stream stream, params BinaryConverter[] converters)
            where T : new() {
            return DeserializeAsync<T>(stream, converters, default);
        }

        public static Task<T> DeserializeAsync<T>(Stream stream, CancellationToken cancellationToken = default)
            where T : new() {
            return DeserializeAsync<T>(stream, [], cancellationToken);
        }

        public static async Task<T> DeserializeAsync<T>(Stream stream, BinaryConverter[] converters, CancellationToken cancellationToken = default)
            where T : new() {
            using var reader = new ZBinaryReader(stream, true);
            return await DeserializeAsync<T>(reader, converters, cancellationToken);
        }

        public static Task<T> DeserializeAsync<T>(ZBinaryReader reader, params BinaryConverter[] converters)
            where T : new() {
            return DeserializeAsync<T>(reader, converters, default);
        }

        public static Task<T> DeserializeAsync<T>(ZBinaryReader reader, CancellationToken cancellationToken = default)
            where T : new() {
            return DeserializeAsync<T>(reader, [], cancellationToken);
        }

        public static async Task<T> DeserializeAsync<T>(ZBinaryReader reader, BinaryConverter[] converters, CancellationToken cancellationToken = default)
            where T : new() {
            return await DeserializeAsync(reader, typeof(T), 0, converters, cancellationToken) is T result ? result : default;
        }

        #region " Private Serialize Methods "

        private static void Serialize(ZBinaryWriter writer, object obj, Type type, int depth, BinaryConverter[] converters) {
            if (converters is not null) {
                foreach (var converter in converters)
                    if (converter.CanConvert(type)) {
                        converter.WriteMethod.Invoke(converter, [writer, obj]);
                        return;
                    }
            }
            foreach (var converter in defaultConverters)
                if (converter.CanConvert(type)) {
                    converter.WriteMethod.Invoke(converter, [writer, obj]);
                    return;
                }

            switch (Type.GetTypeCode(type)) {
                case TypeCode.Boolean:
                    writer.Write((bool)obj);
                    break;
                case TypeCode.Byte:
                    writer.Write((byte)obj);
                    break;
                case TypeCode.SByte:
                    writer.Write((sbyte)obj);
                    break;
                case TypeCode.Int16:
                    writer.Write((short)obj);
                    break;
                case TypeCode.Int32:
                    writer.Write((int)obj);
                    break;
                case TypeCode.Int64:
                    writer.Write((long)obj);
                    break;
                case TypeCode.UInt16:
                    writer.Write((ushort)obj);
                    break;
                case TypeCode.UInt32:
                    writer.Write((uint)obj);
                    break;
                case TypeCode.UInt64:
                    writer.Write((ulong)obj);
                    break;
                case TypeCode.Single:
                    writer.Write((float)obj);
                    break;
                case TypeCode.Double:
                    writer.Write((double)obj);
                    break;
                case TypeCode.Decimal:
                    writer.Write((decimal)obj);
                    break;
                case TypeCode.Char:
                    writer.Write((char)obj);
                    break;
                case TypeCode.String:
                    writer.Write((string)obj);
                    break;
                default:
                    var knownType = GetReflectedType(type);
                    if (knownType.IsArray)
                        SerializeArray(writer, obj as Array, knownType.ElementType, depth, converters);
                    
                    else if (knownType.IsList)
                        SerializeList(writer, obj as IList, knownType.GenericArguments[0], depth, converters);

                    else if (knownType.IsDictionary)
                        SerializeDictionary(writer, obj as IDictionary, knownType.GenericArguments, depth, converters);

                    else if (knownType.IsMemory)
                        SerializeMemory(writer, (Memory<byte>)obj);

                    else if (knownType.IsReadOnlyMemory)
                        SerializeReadOnlyMemory(writer, (ReadOnlyMemory<byte>)obj);
                    else {
                        if (!knownType.IsConstructable)
                            throw new InvalidOperationException($"Type '{type.FullName}' is static or does not have a default constructor.");
                        SerializeObject(writer, obj, knownType, depth, converters);
                    }
                    break;
            }
        }

        private static async Task SerializeAsync(ZBinaryWriter writer, object obj, Type type, int depth, BinaryConverter[] converters, CancellationToken cancellationToken) {
            if (converters is not null) {
                foreach (var converter in converters)
                    if (converter.CanConvert(type)) {
                        await (Task)converter.WriteAsyncMethod.Invoke(converter, [writer, obj, cancellationToken]);
                        return;
                    }
            }
            foreach (var converter in defaultConverters)
                if (converter.CanConvert(type)) {
                    await (Task)converter.WriteAsyncMethod.Invoke(converter, [writer, obj, cancellationToken]);
                    return;
                }

            switch (Type.GetTypeCode(type)) {
                case TypeCode.Boolean:
                    await writer.WriteAsync((bool)obj, cancellationToken);
                    break;
                case TypeCode.Byte:
                    await writer.WriteAsync((byte)obj, cancellationToken);
                    break;
                case TypeCode.SByte:
                    await writer.WriteAsync((sbyte)obj, cancellationToken);
                    break;
                case TypeCode.Int16:
                    await writer.WriteAsync((short)obj, cancellationToken);
                    break;
                case TypeCode.Int32:
                    await writer.WriteAsync((int)obj, cancellationToken);
                    break;
                case TypeCode.Int64:
                    await writer.WriteAsync((long)obj, cancellationToken);
                    break;
                case TypeCode.UInt16:
                    await writer.WriteAsync((ushort)obj, cancellationToken);
                    break;
                case TypeCode.UInt32:
                    await writer.WriteAsync((uint)obj, cancellationToken);
                    break;
                case TypeCode.UInt64:
                    await writer.WriteAsync((ulong)obj, cancellationToken);
                    break;
                case TypeCode.Single:
                    await writer.WriteAsync((float)obj, cancellationToken);
                    break;
                case TypeCode.Double:
                    await writer.WriteAsync((double)obj, cancellationToken);
                    break;
                case TypeCode.Decimal:
                    await writer.WriteAsync((decimal)obj, cancellationToken);
                    break;
                case TypeCode.Char:
                    await writer.WriteAsync((char)obj, cancellationToken);
                    break;
                case TypeCode.String:
                    await writer.WriteAsync((string)obj, cancellationToken);
                    break;
                default:
                    var knownType = GetReflectedType(type);
                    if (knownType.IsArray)
                        await SerializeArrayAsync(writer, obj as Array, knownType.ElementType, depth, converters, cancellationToken);

                    else if (knownType.IsList)
                        await SerializeListAsync(writer, obj as IList, knownType.GenericArguments[0], depth, converters, cancellationToken);

                    else if (knownType.IsDictionary)
                        await SerializeDictionaryAsync(writer, obj as IDictionary, knownType.GenericArguments, depth, converters, cancellationToken);

                    else if (knownType.IsMemory)
                        await SerializeMemoryAsync(writer, (Memory<byte>)obj, cancellationToken);

                    else if (knownType.IsReadOnlyMemory)
                        await SerializeReadOnlyMemoryAsync(writer, (ReadOnlyMemory<byte>)obj, cancellationToken);
                    else {
                        if (!knownType.IsConstructable)
                            throw new InvalidOperationException($"Type '{type.FullName}' is static or does not have a default constructor.");
                        await SerializeObjectAsync(writer, obj, knownType, depth, converters, cancellationToken);
                    }
                    break;
            }
        }

        private static void SerializeArray(ZBinaryWriter writer, Array array, Type elementType, int depth, BinaryConverter[] converters) {
            if (array is null)
                writer.Write7BitEncodedInt(0);
            else if (elementType == ByteType) {
                byte[] tmp = (byte[])array;
                writer.Write7BitEncodedInt(tmp.Length);
                writer.Write(tmp);
            }
            else {
                int length = array.GetLength(0);
                writer.Write7BitEncodedInt(length);
                for (int i = 0; i < length; i++)
                    Serialize(writer, array.GetValue(i), elementType, depth, converters);
            }
        }

        private static async Task SerializeArrayAsync(ZBinaryWriter writer, Array array, Type elementType, int depth, BinaryConverter[] converters, CancellationToken cancellationToken) {
            if (array is null)
                await writer.Write7BitEncodedIntAsync(0, cancellationToken);

            else if (elementType == ByteType) {
                byte[] tmp = (byte[])array;
                await writer.Write7BitEncodedIntAsync(tmp.Length, cancellationToken);
                await writer.WriteAsync(tmp, cancellationToken);
            }
            else {
                int length = array.GetLength(0);
                await writer.Write7BitEncodedIntAsync(length, cancellationToken);
                for (int i = 0; i < length; i++) {
                    await SerializeAsync(writer, array.GetValue(i), elementType, depth, converters, cancellationToken);
                    cancellationToken.ThrowIfCancellationRequested();
                }
            }
        }

#pragma warning disable CA1517 // Use 'ReadOnlyMemory<T>' instead of 'Memory<T>'
        private static void SerializeMemory(ZBinaryWriter writer, Memory<byte> memory) {
            if (memory.IsEmpty)
                writer.Write7BitEncodedInt(0);
            else {
                writer.Write7BitEncodedInt(memory.Length);
                writer.Write(memory);
            }
        }

        private static async Task SerializeMemoryAsync(ZBinaryWriter writer, Memory<byte> memory, CancellationToken cancellationToken) {
            if (memory.IsEmpty)
                await writer.Write7BitEncodedIntAsync(0, cancellationToken);
            else {
                await writer.Write7BitEncodedIntAsync(memory.Length, cancellationToken);
                await writer.WriteAsync(memory, cancellationToken);
            }
        }
#pragma warning restore CA1517 // Use 'ReadOnlyMemory<T>' instead of 'Memory<T>'

        private static void SerializeReadOnlyMemory(ZBinaryWriter writer, ReadOnlyMemory<byte> memory) {
            if (memory.IsEmpty)
                writer.Write7BitEncodedInt(0);
            else {
                writer.Write7BitEncodedInt(memory.Length);
                writer.Write(memory);
            }
        }

        private static async Task SerializeReadOnlyMemoryAsync(ZBinaryWriter writer, ReadOnlyMemory<byte> memory, CancellationToken cancellationToken) {
            if (memory.IsEmpty)
                await writer.Write7BitEncodedIntAsync(0, cancellationToken);
            else {
                await writer.Write7BitEncodedIntAsync(memory.Length, cancellationToken);
                await writer.WriteAsync(memory, cancellationToken);
            }
        }

        private static void SerializeList(ZBinaryWriter writer, IList list, Type elementType, int depth, BinaryConverter[] converters) {
            if (list is null)
                writer.Write7BitEncodedInt(0);
            else {
                writer.Write7BitEncodedInt(list.Count);
                foreach(var item in list)
                    Serialize(writer, item, elementType, depth, converters);
            }
        }

        private static async Task SerializeListAsync(ZBinaryWriter writer, IList list, Type elementType, int depth, BinaryConverter[] converters, CancellationToken cancellationToken) {
            if (list is null)
                await writer.Write7BitEncodedIntAsync(0, cancellationToken);
            else {
                await writer.Write7BitEncodedIntAsync(list.Count, cancellationToken);
                foreach (var item in list) {
                    await SerializeAsync(writer, item, elementType, depth, converters, cancellationToken);
                    cancellationToken.ThrowIfCancellationRequested();
                }
            }
        }

        private static void SerializeDictionary(ZBinaryWriter writer, IDictionary dict, Type[] elementTypes, int depth, BinaryConverter[] converters) {
            if (dict is null)
                writer.Write7BitEncodedInt(0);
            else {
                writer.Write7BitEncodedInt(dict.Count);
                foreach (var key in dict.Keys) {
                    Serialize(writer, key, elementTypes[0], depth, converters);
                    Serialize(writer, dict[key], elementTypes[1], depth, converters);
                }
            }
        }

        private static async Task SerializeDictionaryAsync(ZBinaryWriter writer, IDictionary dict, Type[] elementTypes, int depth, BinaryConverter[] converters, CancellationToken cancellationToken) {
            if (dict is null)
                await writer.Write7BitEncodedIntAsync(0, cancellationToken);
            else {
                await writer.Write7BitEncodedIntAsync(dict.Count, cancellationToken);
                foreach (var key in dict.Keys) {
                    await SerializeAsync(writer, key, elementTypes[0], depth, converters, cancellationToken);
                    await SerializeAsync(writer, dict[key], elementTypes[1], depth, converters, cancellationToken);
                    cancellationToken.ThrowIfCancellationRequested();
                }
            }
        }

        private static void SerializeObject(ZBinaryWriter writer, object obj, ReflectedType type, int depth, BinaryConverter[] converters) {
            depth++;
            if (depth == 1)
                SerializeProperties(writer, obj, type, depth, converters);
            else {
                if (obj is null)
                    writer.Write7BitEncodedInt(0);
                else {
                    using var objWriter = new ZBinaryWriter();
                    SerializeProperties(objWriter, obj, type, depth, converters);

                    writer.Write7BitEncodedInt((int)(objWriter.Length + 1L));

                    objWriter.Position = 0;
                    objWriter.BaseStream.CopyTo(writer.BaseStream);
                }
            }
        }

        private static void SerializeProperties(ZBinaryWriter writer, object obj, ReflectedType type, int depth, BinaryConverter[] converters) {
            foreach (var property in type.Properties) {
                if (property.CanRead)
                    Serialize(writer, property.GetValue(obj), property.PropertyType, depth, converters);
            }
        }

        private static async Task SerializeObjectAsync(ZBinaryWriter writer, object obj, ReflectedType type, int depth, BinaryConverter[] converters, CancellationToken cancellationToken) {
            depth++;
            if (depth == 1)
                await SerializePropertiesAsync(writer, obj, type, depth, converters, cancellationToken);
            else {
                if (obj is null)
                    await writer.Write7BitEncodedIntAsync(0, cancellationToken);
                else {
                    using var objWriter = new ZBinaryWriter();
                    await SerializePropertiesAsync(objWriter, obj, type, depth, converters, cancellationToken);

                    await writer.Write7BitEncodedIntAsync((int)(objWriter.Length + 1L), cancellationToken);

                    objWriter.Position = 0;
                    await objWriter.BaseStream.CopyToAsync(writer.BaseStream, cancellationToken);
                }
            }
        }

        private static async Task SerializePropertiesAsync(ZBinaryWriter writer, object obj, ReflectedType type, int depth, BinaryConverter[] converters, CancellationToken cancellationToken) {
            foreach (var property in type.Properties) {
                if (property.CanRead)
                    await SerializeAsync(writer, property.GetValue(obj), property.PropertyType, depth, converters, cancellationToken);
                cancellationToken.ThrowIfCancellationRequested();
            }
        }

        #endregion

        #region " Private Deserialize Methods "

        private static object Deserialize(ZBinaryReader reader, Type type, int depth, BinaryConverter[] converters) {
            if (converters is not null) {
                foreach (var converter in converters)
                    if (converter.CanConvert(type))
                        return converter.ReadMethod.Invoke(converter, [reader]);
            }
            foreach (var converter in defaultConverters)
                if (converter.CanConvert(type))
                    return converter.ReadMethod.Invoke(converter, [reader]);

            if (type.IsEnum) {
                return Enum.ToObject(type, Deserialize(reader, Enum.GetUnderlyingType(type), depth, converters));
            }

            switch (Type.GetTypeCode(type)) {
                case TypeCode.Boolean:
                    return reader.ReadBoolean();
                case TypeCode.Byte:
                    return reader.ReadByte();
                case TypeCode.SByte:
                    return reader.ReadSByte();
                case TypeCode.Int16:
                    return reader.ReadInt16();
                case TypeCode.Int32:
                    return reader.ReadInt32();
                case TypeCode.Int64:
                    return reader.ReadInt64();
                case TypeCode.UInt16:
                    return reader.ReadUInt16();
                case TypeCode.UInt32:
                    return reader.ReadUInt32();
                case TypeCode.UInt64:
                    return reader.ReadUInt64();
                case TypeCode.Single:
                    return reader.ReadSingle();
                case TypeCode.Double:
                    return reader.ReadDouble();
                case TypeCode.Decimal:
                    return reader.ReadDecimal();
                case TypeCode.Char:
                    return reader.ReadChar();
                case TypeCode.String:
                    return reader.ReadString();
                default:
                    var knownType = GetReflectedType(type);
                    if (knownType.IsArray)
                        return DeserializeArray(reader, knownType.ElementType, depth, converters);

                    else if (knownType.IsList)
                        return DeserializeList(reader, type, knownType.GenericArguments[0], depth, converters);

                    else if (knownType.IsDictionary)
                        return DeserializeDictionary(reader, type, knownType.GenericArguments, depth, converters);

                    else if (knownType.IsMemory)
                        return DeserializeMemory(reader);

                    else if (knownType.IsReadOnlyMemory)
                        return DeserializeReadOnlyMemory(reader);
                    else {
                        if (!knownType.IsConstructable)
                            throw new InvalidOperationException($"Type '{type.FullName}' is static or does not have a default constructor.");
                        return DeserializeObject(reader, knownType, depth, converters);
                    }
            }
        }

        private static async Task<object> DeserializeAsync(ZBinaryReader reader, Type type, int depth, BinaryConverter[] converters, CancellationToken cancellationToken) {
            if (converters is not null) {
                foreach (var converter in converters)
                    if (converter.CanConvert(type)) {
                        var task = (Task)converter.ReadAsyncMethod.Invoke(converter, [reader, cancellationToken]);
                        await task;
                        return converter.ReadAsyncResult.GetValue(task);
                    }
            }
            foreach (var converter in defaultConverters)
                if (converter.CanConvert(type)) {
                    var task = (Task)converter.ReadAsyncMethod.Invoke(converter, [reader, cancellationToken]);
                    await task;
                    return converter.ReadAsyncResult.GetValue(task);
                }

            if (type.IsEnum) {
                return Enum.ToObject(type, await DeserializeAsync(reader, Enum.GetUnderlyingType(type), depth, converters, cancellationToken));
            }

            switch (Type.GetTypeCode(type)) {
                case TypeCode.Boolean:
                    return await reader.ReadBooleanAsync(cancellationToken);
                case TypeCode.Byte:
                    return await reader.ReadByteAsync(cancellationToken);
                case TypeCode.SByte:
                    return await reader.ReadSByteAsync(cancellationToken);
                case TypeCode.Int16:
                    return await reader.ReadInt16Async(cancellationToken);
                case TypeCode.Int32:
                    return await reader.ReadInt32Async(cancellationToken);
                case TypeCode.Int64:
                    return await reader.ReadInt64Async(cancellationToken);
                case TypeCode.UInt16:
                    return await reader.ReadUInt16Async(cancellationToken);
                case TypeCode.UInt32:
                    return await reader.ReadUInt32Async(cancellationToken);
                case TypeCode.UInt64:
                    return await reader.ReadUInt64Async(cancellationToken);
                case TypeCode.Single:
                    return await reader.ReadSingleAsync(cancellationToken);
                case TypeCode.Double:
                    return await reader.ReadDoubleAsync(cancellationToken);
                case TypeCode.Decimal:
                    return await reader.ReadDecimalAsync(cancellationToken);
                case TypeCode.Char:
                    return await reader.ReadCharAsync(cancellationToken);
                case TypeCode.String:
                    return await reader.ReadStringAsync(cancellationToken);
                default:
                    var knownType = GetReflectedType(type);
                    if (knownType.IsArray)
                        return await DeserializeArrayAsync(reader, knownType.ElementType, depth, converters, cancellationToken);

                    else if (knownType.IsList)
                        return await DeserializeListAsync(reader, type, knownType.GenericArguments[0], depth, converters, cancellationToken);

                    else if (knownType.IsDictionary)
                        return await DeserializeDictionaryAsync(reader, type, knownType.GenericArguments, depth, converters, cancellationToken);

                    else if (knownType.IsMemory)
                        return await DeserializeMemoryAsync(reader, cancellationToken);

                    else if (knownType.IsReadOnlyMemory)
                        return await DeserializeReadOnlyMemoryAsync(reader, cancellationToken);

                    else {
                        if (!knownType.IsConstructable)
                            throw new InvalidOperationException($"Type '{type.FullName}' is static or does not have a default constructor.");
                        return await DeserializeObjectAsync(reader, knownType, depth, converters, cancellationToken);
                    }
            }
        }

        private static Array DeserializeArray(ZBinaryReader reader, Type elementType, int depth, BinaryConverter[] converters) {
            int length = reader.Read7BitEncodedInt();
            if (elementType == ByteType) {
                byte[] tmp = new byte[length];
                reader.ReadExactly(tmp);
                return tmp;
            }
            Array array = Array.CreateInstance(elementType, length);
            for (int i = 0; i < length; i++)
                array.SetValue(Deserialize(reader, elementType, depth, converters), i);
            return array;
        }

        private static async Task<Array> DeserializeArrayAsync(ZBinaryReader reader, Type elementType, int depth, BinaryConverter[] converters, CancellationToken cancellationToken) {
            int length = await reader.Read7BitEncodedIntAsync(cancellationToken);
            if (elementType == ByteType) {
                byte[] tmp = new byte[length];
                await reader.ReadExactlyAsync(tmp, cancellationToken);
                return tmp;
            }
            Array array = Array.CreateInstance(elementType, length);
            for (int i = 0; i < length; i++) {
                array.SetValue(await DeserializeAsync(reader, elementType, depth, converters, cancellationToken), i);
                cancellationToken.ThrowIfCancellationRequested();
            }
            return array;
        }

        private static Memory<byte> DeserializeMemory(ZBinaryReader reader) {
            Memory<byte> array = new byte[reader.Read7BitEncodedInt()];
            reader.ReadExactly(array);
            return array;
        }

        private static async Task<Memory<byte>> DeserializeMemoryAsync(ZBinaryReader reader, CancellationToken cancellationToken) {
            Memory<byte> array = new byte[await reader.Read7BitEncodedIntAsync(cancellationToken)];
            await reader.ReadExactlyAsync(array, cancellationToken);
            return array;
        }

        private static ReadOnlyMemory<byte> DeserializeReadOnlyMemory(ZBinaryReader reader) {
            Memory<byte> array = new byte[reader.Read7BitEncodedInt()];
            reader.ReadExactly(array);
            return array;
        }

        private static async Task<ReadOnlyMemory<byte>> DeserializeReadOnlyMemoryAsync(ZBinaryReader reader, CancellationToken cancellationToken) {
            Memory<byte> array = new byte[await reader.Read7BitEncodedIntAsync(cancellationToken)];
            await reader.ReadExactlyAsync(array, cancellationToken);
            return array;
        }

        private static IList DeserializeList(ZBinaryReader reader, Type listType, Type elementType, int depth, BinaryConverter[] converters) {
            int length = reader.Read7BitEncodedInt();

            if (elementType == ByteType) {
                byte[] tmp = new byte[length];
                reader.ReadExactly(tmp);
                return tmp.ToList();
            }

            var list = (IList)Activator.CreateInstance(listType);
            for (int i = 0; i < length; i++)
                list.Add(Deserialize(reader, elementType, depth, converters));
            return list;
        }

        private static async Task<IList> DeserializeListAsync(ZBinaryReader reader, Type listType, Type elementType, int depth, BinaryConverter[] converters, CancellationToken cancellationToken) {
            int length = await reader.Read7BitEncodedIntAsync(cancellationToken);

            if (elementType == ByteType) {
                byte[] tmp = new byte[length];
                await reader.ReadExactlyAsync(tmp, cancellationToken);
                return tmp.ToList();
            }

            var list = (IList)Activator.CreateInstance(listType);
            for (int i = 0; i < length; i++) {
                list.Add(await DeserializeAsync(reader, elementType, depth, converters, cancellationToken));
                cancellationToken.ThrowIfCancellationRequested();
            }
            return list;
        }

        private static IDictionary DeserializeDictionary(ZBinaryReader reader, Type dictType, Type[] elementTypes, int depth, BinaryConverter[] converters) {
            int length = reader.Read7BitEncodedInt();
            var dict = (IDictionary)Activator.CreateInstance(dictType);
            for (int i = 0; i < length; i++) {
                dict.Add(
                    Deserialize(reader, elementTypes[0], depth, converters),
                    Deserialize(reader, elementTypes[1], depth, converters)
                );
            }
            return dict;
        }

        private static async Task<IDictionary> DeserializeDictionaryAsync(ZBinaryReader reader, Type dictType, Type[] elementTypes, int depth, BinaryConverter[] converters, CancellationToken cancellationToken) {
            int length = await reader.Read7BitEncodedIntAsync(cancellationToken);
            var dict = (IDictionary)Activator.CreateInstance(dictType);
            for (int i = 0; i < length; i++) {
                dict.Add(
                    await DeserializeAsync(reader, elementTypes[0], depth, converters, cancellationToken),
                    await DeserializeAsync(reader, elementTypes[1], depth, converters, cancellationToken)
                );
                cancellationToken.ThrowIfCancellationRequested();
            }
            return dict;
        }

        private static object DeserializeObject(ZBinaryReader reader, ReflectedType type, int depth, BinaryConverter[] converters) {
            depth++;
            if (depth == 1)
                return DeserializeProperties(reader, Activator.CreateInstance(type.Type), type, depth, converters);
            else {
                int length = reader.Read7BitEncodedInt();

                if (length == 0) return null;
                if (length == 1) return Activator.CreateInstance(type.Type);

                using var objReader = new ZBinaryReader(reader.ReadBytes(length - 1));
                return DeserializeProperties(objReader, Activator.CreateInstance(type.Type), type, depth, converters);
            }
        }

        private static object DeserializeProperties(ZBinaryReader reader, object obj, ReflectedType type, int depth, BinaryConverter[] converters) {
            foreach (var property in type.Properties) {
                if (property.CanRead) {
                    object value = Deserialize(reader, property.PropertyType, depth, converters);
                    if (property.CanWrite) property.SetValue(obj, value);
                }
            }
            return obj;
        }

        private static async Task<object> DeserializeObjectAsync(ZBinaryReader reader, ReflectedType type, int depth, BinaryConverter[] converters, CancellationToken cancellationToken) {
            depth++;
            if (depth == 1)
                return await DeserializePropertiesAsync(reader, Activator.CreateInstance(type.Type), type, depth, converters, cancellationToken);
            else {
                int length = await reader.Read7BitEncodedIntAsync(cancellationToken);

                if (length == 0) return null;
                if (length == 1) return Activator.CreateInstance(type.Type);

                using var objReader = new ZBinaryReader(await reader.ReadBytesAsync(length - 1, cancellationToken));
                return await DeserializePropertiesAsync(objReader, Activator.CreateInstance(type.Type), type, depth, converters, cancellationToken);
            }
        }

        private static async Task<object> DeserializePropertiesAsync(ZBinaryReader reader, object obj, ReflectedType type, int depth, BinaryConverter[] converters, CancellationToken cancellationToken) {
            foreach (var property in type.Properties) {
                if (property.CanRead) {
                    object value = await DeserializeAsync(reader, property.PropertyType, depth, converters, cancellationToken);
                    if (property.CanWrite) property.SetValue(obj, value);
                    cancellationToken.ThrowIfCancellationRequested();
                }
            }
            return obj;
        }

        #endregion


        public static ReflectedType GetReflectedType(Type type) {
            lock (dictionaryLock) {
                if (!knownTypes.TryGetValue(type, out var knownType)) {
                    knownType = new ReflectedType(type);
                    knownTypes.Add(type, knownType);
                }
                return knownType;
            }
        }

        private static PropertyInfo[] GetProperties(Type type) {
            lock (dictionaryLock) {
                if (!knownTypes.TryGetValue(type, out var knownType)) {
                    knownType = new ReflectedType(type);
                    knownTypes.Add(type, knownType);
                }
                return knownType.Properties;
            }
        }
    }
}