using System.Buffers.Binary;
using Zorbo.Data;
using Zorbo.Net;

namespace Zorbo.Tests.Net
{
    public class FrameAndFrameReaderTests
    {
        [Fact]
        public void Frame_ConstructorsAndProperties_WorkCorrectly() {
            var defaultFrame = new Frame();
            Assert.True(defaultFrame.IsFinal);
            Assert.False(defaultFrame.IsMasked);
            Assert.False(defaultFrame.Incomplete);
            Assert.False(defaultFrame.IsText);
            Assert.False(defaultFrame.IsBinary);

            byte[] payload = [1, 2, 3];
            var textFrame = new Frame(OpCode.Text, payload.Length, payload, masked: true, final: false);
            Assert.Equal(OpCode.Text, textFrame.OpCode);
            Assert.True(textFrame.IsText);
            Assert.False(textFrame.IsBinary);
            Assert.True(textFrame.IsMasked);
            Assert.False(textFrame.IsFinal);
            Assert.Equal(3, textFrame.Length);
            Assert.Same(payload, textFrame.Payload);

            var binFrame = new Frame(OpCode.Binary, 0, [], masked: false);
            Assert.True(binFrame.IsBinary);
            Assert.False(binFrame.IsText);
            Assert.True(binFrame.IsFinal);
        }

        [Theory]
        [InlineData(0, false, true, OpCode.Binary)]
        [InlineData(1, true, true, OpCode.Text)]
        [InlineData(125, false, true, OpCode.Binary)]
        [InlineData(125, true, false, OpCode.Continuation)]
        [InlineData(126, false, true, OpCode.Binary)]
        [InlineData(126, true, true, OpCode.Text)]
        [InlineData(1024, true, false, OpCode.Binary)]
        [InlineData(65535, false, true, OpCode.Binary)]
        [InlineData(65535, true, true, OpCode.Binary)]
        [InlineData(16, true, true, OpCode.Ping)]
        [InlineData(16, false, true, OpCode.Pong)]
        [InlineData(2, true, true, OpCode.Close)]
        public async Task FrameReader_WriteAndRead_RoundTripsSmallAnd16BitFrames(
            int length, bool masked, bool isFinal, OpCode opCode) {

            byte[] original = new byte[length];
            for (int i = 0; i < length; i++)
                original[i] = (byte)((i * 31 + 7) & 0xFF);

            // Clone because WritePayloadAsync masks frame.Payload in place
            byte[] payloadCopy = [.. original];

            var outFrame = new Frame {
                OpCode = opCode,
                IsMasked = masked,
                IsFinal = isFinal,
                Length = length,
                Payload = payloadCopy
            };

            byte[] wire = await FrameReader.WriteAsync(outFrame);
            Assert.Equal(wire.Length, outFrame.TotalSize);

            var inFrame = await FrameReader.ReadAsync(wire);

            Assert.False(inFrame.Incomplete);
            Assert.Equal(opCode, inFrame.OpCode);
            Assert.Equal(masked, inFrame.IsMasked);
            Assert.Equal(isFinal, inFrame.IsFinal);
            Assert.Equal(length, inFrame.Length);
            Assert.Equal(wire.Length, inFrame.TotalSize);
            Assert.Equal(original, inFrame.Payload);
        }

        [Fact]
        public async Task FrameReader_ReadHeaderWithFirstTwoBytes_AndSliceOverload_WorkCorrectly() {
            byte[] original = Enumerable.Range(0, 300).Select(i => (byte)i).ToArray();
            var frame = new Frame(OpCode.Binary, original.Length, [.. original], masked: true, final: true);

            byte[] wire = await FrameReader.WriteAsync(frame);

            // ReadAsync(byte[], index, count)
            byte[] padded = new byte[wire.Length + 10];
            Buffer.BlockCopy(wire, 0, padded, 5, wire.Length);
            var fromSlice = await FrameReader.ReadAsync(padded, 5, wire.Length);
            Assert.False(fromSlice.Incomplete);
            Assert.Equal(original, fromSlice.Payload);

            // ReadHeaderAsync(firstTwoBytes, reader) + ReadPayloadAsync
            using var reader = new ZBinaryReader(wire, 2, wire.Length - 2);
            var header = await FrameReader.ReadHeaderAsync(wire[..2], reader);
            Assert.False(header.Incomplete);
            Assert.Equal(OpCode.Binary, header.OpCode);
            Assert.True(header.IsMasked);
            Assert.True(header.IsFinal);
            Assert.Equal(300, header.Length);

            await FrameReader.ReadPayloadAsync(reader, header);
            Assert.Equal(original, header.Payload);
            Assert.Equal(wire.Length, header.TotalSize);
        }

        [Fact]
        public async Task FrameReader_ReadAsync_Valid64BitLengthFrame_ReadsCorrectly() {
            // Manually encode a valid RFC 6455 64-bit length frame (length = 65536, unmasked)
            const int length = 65536;
            byte[] payload = new byte[length];
            payload[0] = 0xAA;
            payload[^1] = 0x55;

            using var writer = new ZBinaryWriter();
            await writer.WriteAsync((byte)(0x80 | (byte)OpCode.Binary));
            await writer.WriteAsync((byte)127);
            await writer.WriteBigEndianAsync((ulong)length);
            await writer.WriteAsync(payload);

            var read = await FrameReader.ReadAsync(writer.ToArray());
            Assert.False(read.Incomplete);
            Assert.True(read.IsFinal);
            Assert.False(read.IsMasked);
            Assert.Equal(OpCode.Binary, read.OpCode);
            Assert.Equal(length, read.Length);
            Assert.Equal(10 + length, read.TotalSize);
            Assert.Equal(0xAA, read.Payload[0]);
            Assert.Equal(0x55, read.Payload[^1]);
        }

        /// <summary>
        /// BUG: Fixed.
        /// </summary>
        [Fact]
        public async Task FrameReader_WriteAndRead_64BitExtendedLengthFrame_ShouldRoundTrip() {
            const int length = 65536; // > ushort.MaxValue, triggers 127 (64-bit length) branch
            byte[] original = new byte[length];
            for (int i = 0; i < length; i++)
                original[i] = (byte)(i & 0xFF);

            var outFrame = new Frame(OpCode.Binary, length, [.. original], masked: false, final: true);
            byte[] wire = await FrameReader.WriteAsync(outFrame);

            // Header should be 2 + 8 = 10 bytes, plus 65536 payload bytes = 65546 bytes
            Assert.Equal(10 + length, wire.Length);
            Assert.Equal(outFrame.TotalSize, wire.Length);

            var inFrame = await FrameReader.ReadAsync(wire);
            Assert.False(inFrame.Incomplete);
            Assert.Equal(length, inFrame.Length);
            Assert.Equal(original, inFrame.Payload);
        }

        [Fact]
        public async Task FrameReader_IncompleteFrames_SetIncompleteFlagAtAllBoundaries() {
            // 0 bytes
            Assert.True((await FrameReader.ReadAsync([])).Incomplete);

            // 1 byte (missing second header byte)
            Assert.True((await FrameReader.ReadAsync([0x82])).Incomplete);

            // 16-bit length marker with only 1 byte of length
            Assert.True((await FrameReader.ReadAsync([0x82, 126, 0x01])).Incomplete);

            // 64-bit length marker with only 4 bytes of length
            Assert.True((await FrameReader.ReadAsync([0x82, 127, 0, 0, 0, 1])).Incomplete);

            // Masked frame missing mask/payload bytes
            Assert.True((await FrameReader.ReadAsync([0x82, 0x80 | 5, 1, 2])).Incomplete);

            // Unmasked frame with truncated payload
            Assert.True((await FrameReader.ReadAsync([0x82, 5, 1, 2, 3])).Incomplete);

            // ReadHeaderAsync(firstTwoBytes, reader) with incomplete 16-bit and 64-bit headers
            using var r1 = new ZBinaryReader([0x01]);
            Assert.True((await FrameReader.ReadHeaderAsync([0x82, 126], r1)).Incomplete);

            using var r2 = new ZBinaryReader([0, 0, 0]);
            Assert.True((await FrameReader.ReadHeaderAsync([0x82, 127], r2)).Incomplete);
        }

        [Fact]
        public async Task FrameReader_OversizedUInt64Length_ThrowsInvalidDataException() {
            byte[] header = new byte[10];
            header[0] = 0x82;
            header[1] = 127;
            BinaryPrimitives.WriteUInt64BigEndian(header.AsSpan(2), ulong.MaxValue);

            await Assert.ThrowsAsync<InvalidDataException>(async () => await FrameReader.ReadAsync(header));

            using var r = new ZBinaryReader(header, 2, 8);
            await Assert.ThrowsAsync<InvalidDataException>(async () => await FrameReader.ReadHeaderAsync(header[..2], r));
        }
    }
}
