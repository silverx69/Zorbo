using System.Buffers;
using System.Buffers.Binary;
using System.Text;

namespace Zorbo.Data
{
    public class ZBinaryReader : BinaryReader
    {
        Decoder decoder = null;
        Encoding encoding = Encoding.UTF8;

        readonly bool min2BytesPerChar;

        protected const int MaxCharBytesSize = 128;

        public bool CanSeek {
            get { return BaseStream.CanSeek; }
        }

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

        public ZBinaryReader()
            : this(new MemoryStream()) { }

        public ZBinaryReader(byte[] input)
            : this(new MemoryStream(input)) { }

        public ZBinaryReader(byte[] input, Encoding encoding)
            : this(new MemoryStream(input), encoding) { }

        public ZBinaryReader(byte[] input, int offset, int count)
            : this(new MemoryStream(input, offset, count)) { }

        public ZBinaryReader(byte[] input, int offset, int count, Encoding encoding)
            : this(new MemoryStream(input, offset, count), encoding) { }

        public ZBinaryReader(Stream input, bool leaveOpen = false)
            : this(input, Encoding.UTF8, leaveOpen) { }

        public ZBinaryReader(Stream input, Encoding encoding, bool leaveOpen = false)
            : base(input, encoding, leaveOpen) {
            Encoding = encoding;
            min2BytesPerChar = Encoding is UnicodeEncoding;
        }

        public virtual void Clear() {
            BaseStream.SetLength(0);
        }

        public virtual void ReadExactly(Memory<byte> buffer) {
            BaseStream.ReadExactly(buffer.Span);
        }

        public virtual ValueTask ReadExactlyAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) {
            return BaseStream.ReadExactlyAsync(buffer, cancellationToken);
        }

        public virtual ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) {
            return BaseStream.ReadAsync(buffer, cancellationToken);
        }

        public virtual ValueTask<int> ReadAsync(byte[] buffer, int index, int count, CancellationToken cancellationToken = default) {
            return ReadAsync(buffer.AsMemory(index, count), cancellationToken);
        }


        public virtual byte[] ReadBytes(long count) {
            return base.ReadBytes((int)count);
        }

        public virtual async ValueTask<byte[]> ReadBytesAsync(int count, CancellationToken cancellationToken = default) {
            byte[] tmp = new byte[count];
            await BaseStream.ReadExactlyAsync(tmp, cancellationToken);
            return tmp;
        }

        public virtual ValueTask<byte[]> ReadBytesAsync(long count, CancellationToken cancellationToken = default) {
            return ReadBytesAsync((int)count, cancellationToken);
        }

        public virtual async ValueTask<bool> ReadBooleanAsync(CancellationToken cancellationToken = default) {
            return (await ReadByteAsync(cancellationToken)) > 0;
        }

        public virtual async ValueTask<sbyte> ReadSByteAsync(CancellationToken cancellationToken = default) {
            return Convert.ToSByte(await ReadByteAsync(cancellationToken));
        }

        public virtual async ValueTask<byte> ReadByteAsync(CancellationToken cancellationToken = default) {
            return (byte)await ReadByteAsyncInternal(cancellationToken);
        }

        public virtual async ValueTask<short> ReadInt16Async(CancellationToken cancellationToken = default) {
            Memory<byte> tmp = new byte[sizeof(short)];
            await ReadExactlyAsync(tmp, cancellationToken);
            return BinaryPrimitives.ReadInt16LittleEndian(tmp.Span);
        }

        public virtual async ValueTask<ushort> ReadUInt16Async(CancellationToken cancellationToken = default) {
            Memory<byte> tmp = new byte[sizeof(ushort)];
            await ReadExactlyAsync(tmp, cancellationToken);
            return BinaryPrimitives.ReadUInt16LittleEndian(tmp.Span);
        }

        public virtual async ValueTask<int> ReadInt32Async(CancellationToken cancellationToken = default) {
            Memory<byte> tmp = new byte[sizeof(int)];
            await ReadExactlyAsync(tmp, cancellationToken);
            return BinaryPrimitives.ReadInt32LittleEndian(tmp.Span);
        }

        public virtual async ValueTask<uint> ReadUInt32Async(CancellationToken cancellationToken = default) {
            Memory<byte> tmp = new byte[sizeof(uint)];
            await ReadExactlyAsync(tmp, cancellationToken);
            return BinaryPrimitives.ReadUInt32LittleEndian(tmp.Span);
        }

        public virtual async ValueTask<long> ReadInt64Async(CancellationToken cancellationToken = default) {
            Memory<byte> tmp = new byte[sizeof(long)];
            await ReadExactlyAsync(tmp, cancellationToken);
            return BinaryPrimitives.ReadInt64LittleEndian(tmp.Span);
        }

        public virtual async ValueTask<ulong> ReadUInt64Async(CancellationToken cancellationToken = default) {
            Memory<byte> tmp = new byte[sizeof(ulong)];
            await ReadExactlyAsync(tmp, cancellationToken);
            return BinaryPrimitives.ReadUInt64LittleEndian(tmp.Span);
        }

        public virtual async ValueTask<float> ReadSingleAsync(CancellationToken cancellationToken = default) {
            Memory<byte> tmp = new byte[sizeof(float)];
            await ReadExactlyAsync(tmp, cancellationToken);
            return BinaryPrimitives.ReadSingleLittleEndian(tmp.Span);
        }

        public virtual async ValueTask<double> ReadDoubleAsync(CancellationToken cancellationToken = default) {
            Memory<byte> tmp = new byte[sizeof(double)];
            await ReadExactlyAsync(tmp, cancellationToken);
            return BinaryPrimitives.ReadDoubleLittleEndian(tmp.Span);
        }

        public virtual async ValueTask<decimal> ReadDecimalAsync(CancellationToken cancellationToken = default) {
            int[] bits = new int[4];
            for (int i = 0; i < 4; i++) {
                bits[i] = await ReadInt32Async(cancellationToken);
                cancellationToken.ThrowIfCancellationRequested();
            }
            return new decimal(bits);
        }

        public virtual async ValueTask<char> ReadCharAsync(CancellationToken cancellationToken = default) {
            int value = await ReadCharAsyncInternal(cancellationToken);
            if (value == -1) throw new EndOfStreamException();
            return (char)value;
        }

        public virtual async ValueTask<char[]> ReadCharsAsync(CancellationToken cancellationToken = default) {
            int len = Read7BitEncodedInt();
            byte[] tmp = new byte[len];
            await ReadExactlyAsync(tmp, cancellationToken);
            return Encoding.GetChars(tmp);
        }

        public virtual async ValueTask<char[]> ReadCharsAsync(int count, CancellationToken cancellationToken = default) {
            char[] tmp = new char[count];

            int length = await ReadCharsAsyncInternal(tmp, cancellationToken);
            if (length != count) tmp = tmp[..length];

            return tmp;
        }

        public override string ReadString() 
            => ReadString(Read7BitEncodedInt());

        public virtual string ReadString(int count) {
            return Encoding.GetString(ReadBytes(count));
        }

        public virtual string ReadString(long count) {
            return Encoding.GetString(ReadBytes(count));
        }

        public virtual ValueTask<string> ReadStringAsync(CancellationToken cancellationToken = default) {
            return ReadStringAsync(Read7BitEncodedInt(), cancellationToken);
        }

        public virtual async ValueTask<string> ReadStringAsync(int count, CancellationToken cancellationToken = default) {
            return Encoding.GetString(await ReadBytesAsync(count, cancellationToken));
        }

        public virtual async ValueTask<string> ReadStringAsync(long count, CancellationToken cancellationToken = default) {
            return Encoding.GetString(await ReadBytesAsync(count, cancellationToken));
        }

        public virtual short ReadInt16BigEndian() {
            return BinaryPrimitives.ReadInt16BigEndian(ReadBytes(sizeof(short)));
        }

        public virtual ushort ReadUInt16BigEndian() {
            return BinaryPrimitives.ReadUInt16BigEndian(ReadBytes(sizeof(ushort)));
        }

        public virtual int ReadInt32BigEndian() {
            return BinaryPrimitives.ReadInt32BigEndian(ReadBytes(sizeof(int)));
        }

        public virtual uint ReadUInt32BigEndian() {
            return BinaryPrimitives.ReadUInt32BigEndian(ReadBytes(sizeof(uint)));
        }

        public virtual long ReadInt64BigEndian() {
            return BinaryPrimitives.ReadInt64BigEndian(ReadBytes(sizeof(long)));
        }

        public virtual ulong ReadUInt64BigEndian() {
            return BinaryPrimitives.ReadUInt64BigEndian(ReadBytes(sizeof(ulong)));
        }

        public virtual float ReadSingleBigEndian() {
            return BinaryPrimitives.ReadSingleBigEndian(ReadBytes(sizeof(float)));
        }

        public virtual double ReadDoubleBigEndian() {
            return BinaryPrimitives.ReadDoubleBigEndian(ReadBytes(sizeof(double)));
        }

        public virtual async ValueTask<short> ReadInt16BigEndianAsync(CancellationToken cancellationToken = default) {
            Memory<byte> tmp = new byte[sizeof(short)];
            await ReadExactlyAsync(tmp, cancellationToken);
            return BinaryPrimitives.ReadInt16BigEndian(tmp.Span);
        }

        public virtual async ValueTask<ushort> ReadUInt16BigEndianAsync(CancellationToken cancellationToken = default) {
            Memory<byte> tmp = new byte[sizeof(ushort)];
            await ReadExactlyAsync(tmp, cancellationToken);
            return BinaryPrimitives.ReadUInt16BigEndian(tmp.Span);
        }

        public virtual async ValueTask<int> ReadInt32BigEndianAsync(CancellationToken cancellationToken = default) {
            Memory<byte> tmp = new byte[sizeof(int)];
            await ReadExactlyAsync(tmp, cancellationToken);
            return BinaryPrimitives.ReadInt32BigEndian(tmp.Span);
        }

        public virtual async ValueTask<uint> ReadUInt32BigEndianAsync(CancellationToken cancellationToken = default) {
            Memory<byte> tmp = new byte[sizeof(uint)];
            await ReadExactlyAsync(tmp, cancellationToken);
            return BinaryPrimitives.ReadUInt32BigEndian(tmp.Span);
        }

        public virtual async ValueTask<long> ReadInt64BigEndianAsync(CancellationToken cancellationToken = default) {
            Memory<byte> tmp = new byte[sizeof(long)];
            await ReadExactlyAsync(tmp, cancellationToken);
            return BinaryPrimitives.ReadInt64BigEndian(tmp.Span);
        }

        public virtual async ValueTask<ulong> ReadUInt64BigEndianAsync(CancellationToken cancellationToken = default) {
            Memory<byte> tmp = new byte[sizeof(ulong)];
            await ReadExactlyAsync(tmp, cancellationToken);
            return BinaryPrimitives.ReadUInt64BigEndian(tmp.Span);
        }

        public virtual async ValueTask<float> ReadSingleBigEndianAsync(CancellationToken cancellationToken = default) {
            Memory<byte> tmp = new byte[sizeof(float)];
            await ReadExactlyAsync(tmp, cancellationToken);
            return BinaryPrimitives.ReadSingleBigEndian(tmp.Span);
        }

        public virtual async ValueTask<double> ReadDoubleBigEndianAsync(CancellationToken cancellationToken = default) {
            Memory<byte> tmp = new byte[sizeof(double)];
            await ReadExactlyAsync(tmp, cancellationToken);
            return BinaryPrimitives.ReadDoubleBigEndian(tmp.Span);
        }

        static readonly byte[] SingleByte = new byte[1];

        protected virtual async ValueTask<int> ReadByteAsyncInternal(CancellationToken cancellationToken = default) {
            int ret = await BaseStream.ReadAsync(SingleByte, cancellationToken);
            if (ret == 0) return -1;
            return SingleByte[0];
        }

        protected virtual async ValueTask<int> ReadCharAsyncInternal(CancellationToken cancellationToken = default) {
            int charsRead = 0;
            int numBytes;
            long posSav = 0;

            if (BaseStream.CanSeek)
                posSav = BaseStream.Position;

            decoder ??= Encoding.GetDecoder();

            char singleChar = '\0';
            byte[] charBytes = ArrayPool<byte>.Shared.Rent(MaxCharBytesSize);
            try {
                while (charsRead == 0) {
                    numBytes = min2BytesPerChar ? 2 : 1;

                    int r = await ReadByteAsyncInternal(cancellationToken);

                    charBytes[0] = (byte)r;
                    if (r == -1) numBytes = 0;

                    if (numBytes == 2) {
                        r = await ReadByteAsyncInternal(cancellationToken);

                        charBytes[1] = (byte)r;
                        if (r == -1) numBytes = 1;
                    }

                    if (numBytes == 0)
                        return -1;

                    try {
                        charsRead = decoder.GetChars(charBytes.AsSpan()[..numBytes], new Span<char>(ref singleChar), flush: false);
                    }
                    catch {
                        if (BaseStream.CanSeek)
                            BaseStream.Seek(posSav - BaseStream.Position, SeekOrigin.Current);
                        throw;
                    }
                }
            }
            finally { ArrayPool<byte>.Shared.Return(charBytes); }

            return singleChar;
        }

        protected virtual async ValueTask<int> ReadCharsAsyncInternal(Memory<char> buffer, CancellationToken cancellationToken = default) {
            decoder ??= Encoding.GetDecoder();

            int totalCharsRead = 0;
            byte[] charBytes = ArrayPool<byte>.Shared.Rent(MaxCharBytesSize);
            try {
                while (!buffer.IsEmpty) {
                    int numBytes = buffer.Length;

                    if (min2BytesPerChar)
                        numBytes <<= 1;

                    if (numBytes > 1) {
                        numBytes--;
                        if (min2BytesPerChar && numBytes > 2)
                            numBytes -= 2;
                    }

                    ReadOnlyMemory<byte> byteBuffer;

                    if (numBytes > MaxCharBytesSize)
                        numBytes = MaxCharBytesSize;

                    numBytes = await ReadAsync(charBytes.AsMemory()[..numBytes], cancellationToken);
                    byteBuffer = charBytes.AsMemory()[..numBytes];

                    if (byteBuffer.IsEmpty)
                        break;

                    int charsRead = decoder.GetChars(byteBuffer.Span, buffer.Span, flush: false);

                    buffer = buffer[charsRead..];
                    totalCharsRead += charsRead;
                }
            }
            finally { ArrayPool<byte>.Shared.Return(charBytes); }

            return totalCharsRead;
        }

        public byte[] ToArray() {
            byte[] bytes;
            long i = Position;
            if (!BaseStream.CanSeek)
                bytes = ReadBytes((int)Length);
            else {
                Position = 0;
                bytes = ReadBytes((int)Length);
                Position = i;
            }
            return bytes;
        }

        public async Task<byte[]> ToArrayAsync(CancellationToken cancellationToken = default) {
            byte[] bytes;
            long i = Position;
            if (!BaseStream.CanSeek)
                bytes = await ReadBytesAsync((int)Length, cancellationToken);
            else {
                Position = 0;
                bytes = await ReadBytesAsync((int)Length, cancellationToken);
                Position = i;
            }
            return bytes;
        }
    }
}
