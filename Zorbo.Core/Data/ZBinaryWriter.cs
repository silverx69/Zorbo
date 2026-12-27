using System.Buffers.Binary;
using System.Text;

namespace Zorbo.Data
{
    public class ZBinaryWriter : BinaryWriter
    {
        Encoding encoding = Encoding.UTF8;

        public long Length {
            get { return BaseStream.Length; }
        }

        public long Position {
            get { return BaseStream.Position; }
            set { BaseStream.Position = value; }
        }

        public long Remaining {
            get { return Length - Position; }
        }

        public Encoding Encoding {
            get { return encoding; }
            private set { encoding = value; }
        }


        public ZBinaryWriter()
            : this(new MemoryStream()) { }

        public ZBinaryWriter(Encoding encoding)
            : this(new MemoryStream(), encoding) { }

        public ZBinaryWriter(Stream output, bool leaveOpen = false)
            : this(output, Encoding.UTF8, leaveOpen) { }

        public ZBinaryWriter(Stream output, Encoding encoding, bool leaveOpen = false)
            : base(output, encoding, leaveOpen) {
            Encoding = encoding;
        }


        public virtual void Clear() {
            BaseStream.SetLength(0);
        }

        public virtual ValueTask FlushAsync(CancellationToken cancellationToken = default) {
            return new(BaseStream.FlushAsync(cancellationToken));
        }

        public override void Write(byte[] buffer) {
            Write(buffer, 0, buffer.Length);
        }

        public void Write(ReadOnlyMemory<byte> buffer) {
            BaseStream.Write(buffer.Span);
        }

        public override void Write(byte[] buffer, int index, int count) {
            ArgumentNullException.ThrowIfNull(buffer, nameof(buffer));
            BaseStream.Write(buffer, index, count);
        }

        public virtual ValueTask WriteAsync(byte[] buffer, CancellationToken cancellationToken = default) {
            return WriteAsync(buffer, 0, buffer.Length, cancellationToken);
        }

        public virtual ValueTask WriteAsync(byte[] buffer, int index, int count, CancellationToken cancellationToken = default) {
            ArgumentNullException.ThrowIfNull(buffer, nameof(buffer));
            return BaseStream.WriteAsync(buffer.AsMemory(index, count), cancellationToken);
        }

        public virtual ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default) {
            if (buffer.IsEmpty)
                return ValueTask.CompletedTask;
            return BaseStream.WriteAsync(buffer, cancellationToken);
        }

        public virtual ValueTask WriteAsync(bool value, CancellationToken cancellationToken = default) {
            return WriteAsync([(byte)(value ? 1 : 0)], cancellationToken);
        }

        public virtual ValueTask WriteAsync(sbyte value, CancellationToken cancellationToken = default) {
            return WriteAsync([(byte)value], cancellationToken);
        }

        public virtual ValueTask WriteAsync(byte value, CancellationToken cancellationToken = default) {
            return WriteAsync([value], cancellationToken);
        }

        public virtual ValueTask WriteAsync(short value, CancellationToken cancellationToken = default) {
            Memory<byte> tmp = new byte[sizeof(short)];
            BinaryPrimitives.WriteInt16LittleEndian(tmp.Span, value);
            return WriteAsync(tmp, cancellationToken);
        }

        public virtual ValueTask WriteAsync(ushort value, CancellationToken cancellationToken = default) {
            Memory<byte> tmp = new byte[sizeof(ushort)];
            BinaryPrimitives.WriteUInt16LittleEndian(tmp.Span, value);
            return WriteAsync(tmp, cancellationToken);
        }

        public virtual ValueTask WriteAsync(int value, CancellationToken cancellationToken = default) {
            Memory<byte> tmp = new byte[sizeof(int)];
            BinaryPrimitives.WriteInt32LittleEndian(tmp.Span, value);
            return WriteAsync(tmp, cancellationToken);
        }

        public virtual ValueTask WriteAsync(uint value, CancellationToken cancellationToken = default) {
            Memory<byte> tmp = new byte[sizeof(uint)];
            BinaryPrimitives.WriteUInt32LittleEndian(tmp.Span, value);
            return WriteAsync(tmp, cancellationToken);
        }

        public virtual ValueTask WriteAsync(long value, CancellationToken cancellationToken = default) {
            Memory<byte> tmp = new byte[sizeof(long)];
            BinaryPrimitives.WriteInt64LittleEndian(tmp.Span, value);
            return WriteAsync(tmp, cancellationToken);
        }

        public virtual ValueTask WriteAsync(ulong value, CancellationToken cancellationToken = default) {
            Memory<byte> tmp = new byte[sizeof(ulong)];
            BinaryPrimitives.WriteUInt64LittleEndian(tmp.Span, value);
            return WriteAsync(tmp, cancellationToken);
        }

        public virtual ValueTask WriteAsync(float value, CancellationToken cancellationToken = default) {
            Memory<byte> tmp = new byte[sizeof(float)];
            BinaryPrimitives.WriteSingleLittleEndian(tmp.Span, value);
            return WriteAsync(tmp, cancellationToken);
        }

        public virtual ValueTask WriteAsync(double value, CancellationToken cancellationToken = default) {
            Memory<byte> tmp = new byte[sizeof(double)];
            BinaryPrimitives.WriteDoubleLittleEndian(tmp.Span, value);
            return WriteAsync(tmp, cancellationToken);
        }

        public virtual async ValueTask WriteAsync(decimal value, CancellationToken cancellationToken = default) {
            int[] bits = decimal.GetBits(value);
            for (int i = 0; i < bits.Length; i++) {
                await WriteAsync(bits[i], cancellationToken);
                cancellationToken.ThrowIfCancellationRequested();
            }
        }

        public virtual ValueTask WriteAsync(char value, CancellationToken cancellationToken = default) {
            return WriteAsync(Encoding.GetBytes([value]), cancellationToken);
        }

        public virtual async ValueTask WriteAsync(char[] value, bool prefix = true, CancellationToken cancellationToken = default) {
            if (prefix)
                await Write7BitEncodedIntAsync(Encoding.GetByteCount(value), cancellationToken);
            await WriteAsync(Encoding.GetBytes(value), cancellationToken);
        }

        public virtual async ValueTask WriteAsync(char[] value, int index, int count, bool prefix = true, CancellationToken cancellationToken = default) {
            if (prefix)
                await Write7BitEncodedIntAsync(Encoding.GetByteCount(value, index, count), cancellationToken);
            await WriteAsync(Encoding.GetBytes(value, index, count), cancellationToken);
        }

        public override void Write(string value) {
            Write(value, true);
        }

        public virtual void Write(string value, bool prefix) {
            value ??= string.Empty;
            if (prefix) {
                Write7BitEncodedInt(Encoding.GetByteCount(value));
                Write(Encoding.GetBytes(value));
            }
            else {
                Write(Encoding.GetBytes(value));
            }
        }

        public virtual ValueTask WriteAsync(string value, CancellationToken cancellationToken = default) {
            return WriteAsync(value, true, cancellationToken);
        }

        public virtual async ValueTask WriteAsync(string value, bool prefix, CancellationToken cancellationToken = default) {
            value ??= string.Empty;
            if (prefix) {
                await Write7BitEncodedIntAsync(Encoding.GetByteCount(value), cancellationToken);
                await WriteAsync(Encoding.GetBytes(value), cancellationToken);
            }
            else {
                await WriteAsync(Encoding.GetBytes(value), cancellationToken);
            }
        }

        public virtual void WriteBigEndian(short value) {
            Memory<byte> tmp = new byte[sizeof(short)];
            BinaryPrimitives.WriteInt16BigEndian(tmp.Span, value);
            Write(tmp);
        }

        public virtual void WriteBigEndian(ushort value) {
            Memory<byte> tmp = new byte[sizeof(ushort)];
            BinaryPrimitives.WriteUInt16BigEndian(tmp.Span, value);
            Write(tmp);
        }

        public virtual void WriteBigEndian(int value) {
            Memory<byte> tmp = new byte[sizeof(int)];
            BinaryPrimitives.WriteInt32BigEndian(tmp.Span, value);
            Write(tmp);
        }

        public virtual void WriteBigEndian(uint value) {
            Memory<byte> tmp = new byte[sizeof(uint)];
            BinaryPrimitives.WriteUInt32BigEndian(tmp.Span, value);
            Write(tmp);
        }

        public virtual void WriteBigEndian(long value) {
            Memory<byte> tmp = new byte[sizeof(long)];
            BinaryPrimitives.WriteInt64BigEndian(tmp.Span, value);
            Write(tmp);
        }

        public virtual void WriteBigEndian(ulong value) {
            Memory<byte> tmp = new byte[sizeof(ulong)];
            BinaryPrimitives.WriteUInt64BigEndian(tmp.Span, value);
            Write(tmp);
        }

        public virtual void WriteBigEndian(float value) {
            Memory<byte> tmp = new byte[sizeof(float)];
            BinaryPrimitives.WriteSingleBigEndian(tmp.Span, value);
            Write(tmp);
        }

        public virtual void WriteBigEndian(double value) {
            Memory<byte> tmp = new byte[sizeof(double)];
            BinaryPrimitives.WriteDoubleBigEndian(tmp.Span, value);
            Write(tmp);
        }

        public virtual ValueTask WriteBigEndianAsync(short value, CancellationToken cancellationToken = default) {
            Memory<byte> tmp = new byte[sizeof(short)];
            BinaryPrimitives.WriteInt16BigEndian(tmp.Span, value);
            return WriteAsync(tmp, cancellationToken);
        }

        public virtual ValueTask WriteBigEndianAsync(ushort value, CancellationToken cancellationToken = default) {
            Memory<byte> tmp = new byte[sizeof(ushort)];
            BinaryPrimitives.WriteUInt16BigEndian(tmp.Span, value);
            return WriteAsync(tmp, cancellationToken);
        }

        public virtual ValueTask WriteBigEndianAsync(int value, CancellationToken cancellationToken = default) {
            Memory<byte> tmp = new byte[sizeof(int)];
            BinaryPrimitives.WriteInt32BigEndian(tmp.Span, value);
            return WriteAsync(tmp, cancellationToken);
        }

        public virtual ValueTask WriteBigEndianAsync(uint value, CancellationToken cancellationToken = default) {
            Memory<byte> tmp = new byte[sizeof(uint)];
            BinaryPrimitives.WriteUInt32BigEndian(tmp.Span, value);
            return WriteAsync(tmp, cancellationToken);
        }

        public virtual ValueTask WriteBigEndianAsync(long value, CancellationToken cancellationToken = default) {
            Memory<byte> tmp = new byte[sizeof(long)];
            BinaryPrimitives.WriteInt64BigEndian(tmp.Span, value);
            return WriteAsync(tmp, cancellationToken);
        }

        public virtual ValueTask WriteBigEndianAsync(ulong value, CancellationToken cancellationToken = default) {
            Memory<byte> tmp = new byte[sizeof(ulong)];
            BinaryPrimitives.WriteUInt64BigEndian(tmp.Span, value);
            return WriteAsync(tmp, cancellationToken);
        }

        public virtual ValueTask WriteBigEndianAsync(float value, CancellationToken cancellationToken = default) {
            Memory<byte> tmp = new byte[sizeof(float)];
            BinaryPrimitives.WriteSingleBigEndian(tmp.Span, value);
            return WriteAsync(tmp, cancellationToken);
        }

        public virtual ValueTask WriteBigEndianAsync(double value, CancellationToken cancellationToken = default) {
            Memory<byte> tmp = new byte[sizeof(double)];
            BinaryPrimitives.WriteDoubleBigEndian(tmp.Span, value);
            return WriteAsync(tmp, cancellationToken);
        }

        public virtual async ValueTask Write7BitEncodedIntAsync(int value, CancellationToken cancellationToken = default) {
            uint uValue = (uint)value;

            while (uValue > 0x7Fu) {
                await WriteAsync((byte)(uValue | ~0x7Fu), cancellationToken);
                uValue >>= 7;
            }

            await WriteAsync((byte)uValue, cancellationToken);
        }

        public virtual async ValueTask Write7BitEncodedInt64Async(long value, CancellationToken cancellationToken = default) {
            ulong uValue = (ulong)value;

            while (uValue > 0x7Fu) {
                await WriteAsync((byte)((uint)uValue | ~0x7Fu), cancellationToken);
                uValue >>= 7;
            }

            await WriteAsync((byte)uValue, cancellationToken);
        }

        public byte[] ToArray() {
            long i = Position;
            byte[] b = new byte[Length];
            if (!BaseStream.CanSeek)
                BaseStream.ReadExactly(b, 0, (int)Length);
            else {
                Position = 0;
                BaseStream.ReadExactly(b, 0, (int)Length);
                Position = i;
            }
            return b;
        }

        public async Task<byte[]> ToArrayAsync(CancellationToken cancellationToken = default) {
            long i = Position;
            byte[] b = new byte[Length];
            if (!BaseStream.CanSeek)
                await BaseStream.ReadExactlyAsync(b.AsMemory(0, (int)Length), cancellationToken);
            else {
                Position = 0;
                await BaseStream.ReadExactlyAsync(b.AsMemory(0, (int)Length), cancellationToken);
                Position = i;
            }
            return b;
        }
    }
}