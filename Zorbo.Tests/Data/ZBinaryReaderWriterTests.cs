using System.Buffers.Binary;
using System.Text;
using Zorbo.Data;

namespace Zorbo.Tests.Data
{
    public class ZBinaryReaderWriterTests
    {
        [Fact]
        public async Task Constructors_StreamPosition_Clear_FlushAsync_AndToArray_PreservePosition() {
            using var backing = new MemoryStream();
            using (var writer = new ZBinaryWriter(backing, Encoding.UTF8, leaveOpen: true)) {
                Assert.Equal(Encoding.UTF8, writer.Encoding);
                Assert.Equal(0, writer.Length);
                Assert.Equal(0, writer.Position);
                Assert.Equal(0, writer.Remaining);

                writer.Write(new byte[] { 10, 20, 30, 40, 50 });
                await writer.FlushAsync();

                Assert.Equal(5, writer.Length);
                Assert.Equal(5, writer.Position);
                Assert.Equal(0, writer.Remaining);

                writer.Position = 2;
                Assert.Equal(3, writer.Remaining);

                byte[] arrSync = writer.ToArray();
                Assert.Equal([10, 20, 30, 40, 50], arrSync);
                Assert.Equal(2, writer.Position);

                byte[] arrAsync = await writer.ToArrayAsync();
                Assert.Equal([10, 20, 30, 40, 50], arrAsync);
                Assert.Equal(2, writer.Position);
            }

            // Stream remained open because leaveOpen: true
            Assert.True(backing.CanRead);
            backing.Position = 0;

            using (var reader = new ZBinaryReader(backing, leaveOpen: true)) {
                Assert.True(reader.CanSeek);
                Assert.Equal(5, reader.Length);
                Assert.Equal(5, reader.Remaining);

                Assert.Equal(10, reader.ReadByte());
                Assert.Equal(1, reader.Position);
                Assert.Equal(4, reader.Remaining);

                Assert.Equal([10, 20, 30, 40, 50], reader.ToArray());
                Assert.Equal(1, reader.Position);

                Assert.Equal([10, 20, 30, 40, 50], await reader.ToArrayAsync());
                Assert.Equal(1, reader.Position);

                reader.Clear();
                Assert.Equal(0, reader.Length);
                Assert.Equal(0, reader.Remaining);
            }

            Assert.True(backing.CanWrite);

            // Slice constructor
            byte[] full = [0, 1, 2, 3, 4, 5];
            using var sliceReader = new ZBinaryReader(full, 2, 3, Encoding.ASCII);
            Assert.Equal(Encoding.ASCII, sliceReader.Encoding);
            Assert.Equal(3, sliceReader.Length);
            Assert.Equal([2, 3, 4], sliceReader.ReadBytes(3L));
        }

        [Fact]
        public void SyncWriteAndRead_AllPrimitivesStringsAndBuffers_RoundTrip() {
            using var writer = new ZBinaryWriter();

            writer.Write(true);
            writer.Write(false);
            writer.Write((byte)0xAB);
            writer.Write((sbyte)-42);
            writer.Write((short)-12345);
            writer.Write((ushort)54321);
            writer.Write(-123456789);
            writer.Write(3456789012u);
            writer.Write(-9876543210123456L);
            writer.Write(18000000000000000000UL);
            writer.Write(3.14159f);
            writer.Write(2.718281828459045d);
            writer.Write(123456.7890123m);
            writer.Write('Z');
            writer.Write("Hello, Zorbo! 🚀");
            writer.Write((string)null); // treated as string.Empty
            writer.Write("RAW_UTF8", prefix: false);
            writer.Write(new ReadOnlyMemory<byte>([9, 8, 7]));
            writer.Write(new byte[] { 99, 1, 2, 3, 99 }, 1, 3);

            byte[] data = writer.ToArray();
            using var reader = new ZBinaryReader(data);

            Assert.True(reader.ReadBoolean());
            Assert.False(reader.ReadBoolean());
            Assert.Equal((byte)0xAB, reader.ReadByte());
            Assert.Equal((sbyte)-42, reader.ReadSByte());
            Assert.Equal((short)-12345, reader.ReadInt16());
            Assert.Equal((ushort)54321, reader.ReadUInt16());
            Assert.Equal(-123456789, reader.ReadInt32());
            Assert.Equal(3456789012u, reader.ReadUInt32());
            Assert.Equal(-9876543210123456L, reader.ReadInt64());
            Assert.Equal(18000000000000000000UL, reader.ReadUInt64());
            Assert.Equal(3.14159f, reader.ReadSingle());
            Assert.Equal(2.718281828459045d, reader.ReadDouble());
            Assert.Equal(123456.7890123m, reader.ReadDecimal());
            Assert.Equal('Z', reader.ReadChar());
            Assert.Equal("Hello, Zorbo! 🚀", reader.ReadString());
            Assert.Equal(string.Empty, reader.ReadString());
            Assert.Equal("RAW", reader.ReadString(3));
            Assert.Equal("_UTF8", reader.ReadString(5L));

            byte[] exact = new byte[3];
            reader.ReadExactly(exact);
            Assert.Equal([9, 8, 7], exact);
            Assert.Equal([1, 2, 3], reader.ReadBytes(3L));
            Assert.Equal(0, reader.Remaining);
        }

        [Fact]
        public async Task AsyncWriteAndRead_AllPrimitivesStringsCharsAndBuffers_RoundTrip() {
            using var writer = new ZBinaryWriter();

            await writer.WriteAsync(true);
            await writer.WriteAsync(false);
            await writer.WriteAsync((byte)0xFE);
            await writer.WriteAsync((sbyte)120);
            await writer.WriteAsync((short)-32000);
            await writer.WriteAsync((ushort)65000);
            await writer.WriteAsync(-2000000000);
            await writer.WriteAsync(4000000000u);
            await writer.WriteAsync(long.MinValue);
            await writer.WriteAsync(ulong.MaxValue);
            await writer.WriteAsync(-12.5f);
            await writer.WriteAsync(Math.PI);
            await writer.WriteAsync(-99999999.123456m);
            await writer.WriteAsync('Ω');
            await writer.WriteAsync("hello".ToCharArray(), prefix: true);
            await writer.WriteAsync("xxABCxx".ToCharArray(), 2, 3, prefix: true);
            await writer.WriteAsync("XYZ".ToCharArray(), prefix: false);
            await writer.WriteAsync("Async Zorbo 🎉");
            await writer.WriteAsync((string)null);
            await writer.WriteAsync("UNPREFIXED", prefix: false);
            await writer.WriteAsync(ReadOnlyMemory<byte>.Empty); // no-op
            await writer.WriteAsync(new byte[] { 4, 5, 6 });
            await writer.WriteAsync(new byte[] { 0, 7, 8, 0 }, 1, 2);

            byte[] data = await writer.ToArrayAsync();
            using var reader = new ZBinaryReader(data);

            Assert.True(await reader.ReadBooleanAsync());
            Assert.False(await reader.ReadBooleanAsync());
            Assert.Equal((byte)0xFE, await reader.ReadByteAsync());
            Assert.Equal((sbyte)120, await reader.ReadSByteAsync());
            Assert.Equal((short)-32000, await reader.ReadInt16Async());
            Assert.Equal((ushort)65000, await reader.ReadUInt16Async());
            Assert.Equal(-2000000000, await reader.ReadInt32Async());
            Assert.Equal(4000000000u, await reader.ReadUInt32Async());
            Assert.Equal(long.MinValue, await reader.ReadInt64Async());
            Assert.Equal(ulong.MaxValue, await reader.ReadUInt64Async());
            Assert.Equal(-12.5f, await reader.ReadSingleAsync());
            Assert.Equal(Math.PI, await reader.ReadDoubleAsync());
            Assert.Equal(-99999999.123456m, await reader.ReadDecimalAsync());
            Assert.Equal('Ω', await reader.ReadCharAsync());
            Assert.Equal("hello".ToCharArray(), await reader.ReadCharsAsync());
            Assert.Equal("ABC".ToCharArray(), await reader.ReadCharsAsync());
            Assert.Equal("XYZ".ToCharArray(), await reader.ReadCharsAsync(3));
            Assert.Equal("Async Zorbo 🎉", await reader.ReadStringAsync());
            Assert.Equal(string.Empty, await reader.ReadStringAsync());
            Assert.Equal("UNPRE", await reader.ReadStringAsync(5));
            Assert.Equal("FIXED", await reader.ReadStringAsync(5L));
            Assert.Equal([4, 5, 6], await reader.ReadBytesAsync(3));
            Assert.Equal([7, 8], await reader.ReadBytesAsync(2L));
            Assert.Equal(0, reader.Remaining);
        }

        [Fact]
        public async Task UnicodeEncoding_AsyncCharAndStringRoundTrip() {
            using var writer = new ZBinaryWriter(Encoding.Unicode);
            await writer.WriteAsync('Δ');
            await writer.WriteAsync("ZorboΩ".ToCharArray(), prefix: false);
            await writer.WriteAsync("UnicodeString");

            using var reader = new ZBinaryReader(writer.ToArray(), Encoding.Unicode);
            Assert.Equal('Δ', await reader.ReadCharAsync());
            Assert.Equal("ZorboΩ".ToCharArray(), await reader.ReadCharsAsync(6));
            Assert.Equal("UnicodeString", await reader.ReadStringAsync());
        }

        [Fact]
        public async Task BigEndian_SyncAndAsync_MatchNetworkByteOrder() {
            using var syncWriter = new ZBinaryWriter();
            syncWriter.WriteBigEndian((short)0x1234);
            syncWriter.WriteBigEndian((ushort)0xABCD);
            syncWriter.WriteBigEndian(0x01020304);
            syncWriter.WriteBigEndian(0xDEADBEEFu);
            syncWriter.WriteBigEndian(0x0102030405060708L);
            syncWriter.WriteBigEndian(0xFEDCBA9876543210UL);
            syncWriter.WriteBigEndian(123.456f);
            syncWriter.WriteBigEndian(-9876.54321d);

            using var asyncWriter = new ZBinaryWriter();
            await asyncWriter.WriteBigEndianAsync((short)0x1234);
            await asyncWriter.WriteBigEndianAsync((ushort)0xABCD);
            await asyncWriter.WriteBigEndianAsync(0x01020304);
            await asyncWriter.WriteBigEndianAsync(0xDEADBEEFu);
            await asyncWriter.WriteBigEndianAsync(0x0102030405060708L);
            await asyncWriter.WriteBigEndianAsync(0xFEDCBA9876543210UL);
            await asyncWriter.WriteBigEndianAsync(123.456f);
            await asyncWriter.WriteBigEndianAsync(-9876.54321d);

            byte[] syncBytes = syncWriter.ToArray();
            byte[] asyncBytes = await asyncWriter.ToArrayAsync();
            Assert.Equal(syncBytes, asyncBytes);

            // Verify actual big-endian wire bytes for first short (0x12, 0x34)
            Assert.Equal(0x12, syncBytes[0]);
            Assert.Equal(0x34, syncBytes[1]);
            Assert.Equal(0x1234, BinaryPrimitives.ReadInt16BigEndian(syncBytes.AsSpan(0, 2)));

            using var syncReader = new ZBinaryReader(syncBytes);
            Assert.Equal((short)0x1234, syncReader.ReadInt16BigEndian());
            Assert.Equal((ushort)0xABCD, syncReader.ReadUInt16BigEndian());
            Assert.Equal(0x01020304, syncReader.ReadInt32BigEndian());
            Assert.Equal(0xDEADBEEFu, syncReader.ReadUInt32BigEndian());
            Assert.Equal(0x0102030405060708L, syncReader.ReadInt64BigEndian());
            Assert.Equal(0xFEDCBA9876543210UL, syncReader.ReadUInt64BigEndian());
            Assert.Equal(123.456f, syncReader.ReadSingleBigEndian());
            Assert.Equal(-9876.54321d, syncReader.ReadDoubleBigEndian());

            using var asyncReader = new ZBinaryReader(asyncBytes);
            Assert.Equal((short)0x1234, await asyncReader.ReadInt16BigEndianAsync());
            Assert.Equal((ushort)0xABCD, await asyncReader.ReadUInt16BigEndianAsync());
            Assert.Equal(0x01020304, await asyncReader.ReadInt32BigEndianAsync());
            Assert.Equal(0xDEADBEEFu, await asyncReader.ReadUInt32BigEndianAsync());
            Assert.Equal(0x0102030405060708L, await asyncReader.ReadInt64BigEndianAsync());
            Assert.Equal(0xFEDCBA9876543210UL, await asyncReader.ReadUInt64BigEndianAsync());
            Assert.Equal(123.456f, await asyncReader.ReadSingleBigEndianAsync());
            Assert.Equal(-9876.54321d, await asyncReader.ReadDoubleBigEndianAsync());
        }

        [Fact]
        public async Task EndOfStreamAndNullValidation_BehaveAsExpected() {
            using var writer = new ZBinaryWriter();
            Assert.Throws<ArgumentNullException>(() => writer.Write((byte[])null, 0, 0));
            await Assert.ThrowsAsync<ArgumentNullException>(async () => await writer.WriteAsync((byte[])null, 0, 0));

            using var emptyReader = new ZBinaryReader();
            await Assert.ThrowsAsync<EndOfStreamException>(async () => await emptyReader.ReadCharAsync());
            await Assert.ThrowsAsync<EndOfStreamException>(async () => await emptyReader.ReadInt32Async());
            Assert.Empty(await emptyReader.ReadCharsAsync(5));

            byte[] buf = new byte[4];
            Assert.Equal(0, await emptyReader.ReadAsync(buf, 0, buf.Length));
        }

        /// <summary>
        /// BUG: Fixed.
        /// </summary>
        [Theory]
        [InlineData((sbyte)-1)]
        [InlineData(sbyte.MinValue)]
        public async Task WriteAsync_NegativeSByte_ShouldWriteTwosComplementByte(sbyte value) {
            using var writer = new ZBinaryWriter();
            await writer.WriteAsync(value);

            using var reader = new ZBinaryReader(writer.ToArray());
            Assert.Equal(value, reader.ReadSByte());
        }

        /// <summary>
        /// BUG: Fixed.
        /// </summary>
        [Theory]
        [InlineData((sbyte)-1)]
        [InlineData(sbyte.MinValue)]
        public async Task ReadSByteAsync_NegativeSByte_ShouldDecodeTwosComplementByte(sbyte value) {
            using var writer = new ZBinaryWriter();
            writer.Write(value);

            using var reader = new ZBinaryReader(writer.ToArray());
            Assert.Equal(value, await reader.ReadSByteAsync());
        }

        /// <summary>
        /// BUG: Fixed.
        /// </summary>
        [Fact]
        public async Task ReadByteAsync_AtEndOfStream_ShouldThrowEndOfStreamException() {
            using var emptyReader = new ZBinaryReader([]);
            await Assert.ThrowsAsync<EndOfStreamException>(async () => await emptyReader.ReadByteAsync());
        }
    }
}
