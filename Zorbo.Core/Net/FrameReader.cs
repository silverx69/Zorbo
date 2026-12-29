using System.Buffers;
using System.Security.Cryptography;
using Zorbo.Data;

namespace Zorbo.Net
{
    public static class FrameReader
    {
        static readonly Random Random = new();

        public static async Task<byte[]> WriteAsync(Frame frame, CancellationToken cancellationToken = default) {
            using var writer = new ZBinaryWriter();
            await WriteAsync(writer, frame, cancellationToken);
            return await writer.ToArrayAsync(cancellationToken);
        }

        public static async Task WriteAsync(ZBinaryWriter writer, Frame frame, CancellationToken cancellationToken = default) {
            await WriteHeaderAsync(writer, frame, cancellationToken);
            await WritePayloadAsync(writer, frame, cancellationToken);
        }

        public static async Task WriteHeaderAsync(ZBinaryWriter writer, Frame frame, CancellationToken cancellationToken = default) {
            frame.TotalSize = 0;

            long length = frame.Length;

            byte first = (byte)(frame.IsFinal ? 0b1_0_0_0_0000 : 0b0_0_0_0_0000);
            byte second = (byte)(frame.IsMasked ? 0b1_0000000 : 0b0_0000000);

            await writer.WriteAsync((byte)(first + frame.OpCode), cancellationToken);

            frame.TotalSize += 1;

            if (length <= 125) {
                await writer.WriteAsync((byte)(second | length), cancellationToken);
                frame.TotalSize += 1;
            }
            else if (length <= ushort.MaxValue) {
                await writer.WriteAsync((byte)(second | 126), cancellationToken);
                await writer.WriteBigEndianAsync((ushort)length, cancellationToken);
                frame.TotalSize += 3;
            }
            else {
                await writer.WriteAsync((byte)(second | 127), cancellationToken);
                await writer.WriteBigEndianAsync(length, cancellationToken);
                frame.TotalSize += 9;
            }
        }

        public static async Task WritePayloadAsync(ZBinaryWriter writer, Frame frame, CancellationToken cancellationToken = default) {
            byte[] input = frame.Payload;
            int length = (int)frame.Length;

            if (frame.IsMasked) {
                byte[] buffer = ArrayPool<byte>.Shared.Rent(length + 4);
                try {
                    RandomNumberGenerator.Fill(buffer.AsSpan(0, 4));

                    for (int i = 0; i < length; i++)
                        buffer[i + 4] = (byte)(input[i] ^ buffer[i & 3]);

                    await writer.WriteAsync(buffer, 0, length + 4, cancellationToken);

                    frame.TotalSize += 4;
                }
                finally { ArrayPool<byte>.Shared.Return(buffer); }
            }
            else await writer.WriteAsync(input, 0, length, cancellationToken);

            frame.TotalSize += length;
        }

        public static Task<Frame> ReadAsync(byte[] input, CancellationToken cancellationToken = default) {
            return ReadAsync(input, 0, input.Length, cancellationToken);
        }

        public static async Task<Frame> ReadAsync(byte[] input, int index, int count, CancellationToken cancellationToken = default) {
            using var reader = new ZBinaryReader(input, index, count);
            return await ReadAsync(reader, cancellationToken);
        }

        public static async Task<Frame> ReadAsync(ZBinaryReader reader, CancellationToken cancellationToken = default) {
            var frame = await ReadHeaderAsync(reader, cancellationToken);
            if (frame.Incomplete) return frame;
            return await ReadPayloadAsync(reader, frame, cancellationToken);
        }

        public static async Task<Frame> ReadHeaderAsync(ZBinaryReader reader, CancellationToken cancellationToken = default) {
            var frame = new Frame();

            if (reader.CanSeek && reader.Remaining < 1L) {
                frame.Incomplete = true;
                return frame;
            }

            byte first = await reader.ReadByteAsync(cancellationToken);

            frame.IsFinal = first >= 128;
            frame.OpCode = (OpCode)(first & 15);
            frame.TotalSize = 1;

            if (reader.CanSeek && reader.Remaining < 1L) {
                frame.Incomplete = true;
                return frame;
            }

            byte second = await reader.ReadByteAsync(cancellationToken);

            frame.Length = second & 127;
            frame.IsMasked = second >= 128;
            frame.TotalSize = 2;

            if (frame.Length == 126) {
                if (reader.CanSeek && reader.Remaining < 2) {
                    frame.Incomplete = true;
                    return frame;
                }
                frame.Length = await reader.ReadUInt16BigEndianAsync(cancellationToken);
                frame.TotalSize += 2;
            }
            else if (frame.Length == 127) {
                if (reader.CanSeek && reader.Remaining < 8) {
                    frame.Incomplete = true;
                    return frame;
                }
                ulong length = await reader.ReadUInt64BigEndianAsync(cancellationToken);

                if (length > (long.MaxValue - 1))
                    throw new InvalidDataException("Invalid frame payload length.");

                frame.Length = (long)length;
                frame.TotalSize += 8;
            }

            return frame;
        }

        public static async Task<Frame> ReadHeaderAsync(byte[] firstTwoBytes, ZBinaryReader reader, CancellationToken cancellationToken = default) {
            var frame = new Frame();
            byte first = firstTwoBytes[0];

            frame.IsFinal = first >= 128;
            frame.OpCode = (OpCode)(first & 15);
            frame.TotalSize = 1;

            byte second = firstTwoBytes[1];

            frame.Length = second & 127;
            frame.IsMasked = second >= 128;
            frame.TotalSize = 2;

            if (frame.Length == 126) {
                if (reader.CanSeek && reader.Remaining < 2) {
                    frame.Incomplete = true;
                    return frame;
                }
                frame.Length = await reader.ReadUInt16BigEndianAsync(cancellationToken);
                frame.TotalSize += 2;
            }
            else if (frame.Length == 127) {
                if (reader.CanSeek && reader.Remaining < 8) {
                    frame.Incomplete = true;
                    return frame;
                }
                ulong length = await reader.ReadUInt64BigEndianAsync(cancellationToken);

                if (length > (long.MaxValue - 1))
                    throw new InvalidDataException("Invalid frame payload length.");

                frame.Length = (long)length;
                frame.TotalSize += 8;
            }

            return frame;
        }

        public static async Task<Frame> ReadPayloadAsync(ZBinaryReader reader, Frame frame, CancellationToken cancellationToken = default) {
            if (frame.IsMasked) {
                if (reader.CanSeek && frame.Length > (reader.Remaining - 4L)) {
                    frame.Incomplete = true;
                    return frame;
                }

                byte[] mask = await reader.ReadBytesAsync(4, cancellationToken);
                byte[] payload = await reader.ReadBytesAsync(frame.Length, cancellationToken);

                for (int i = 0; i < payload.Length; i++)
                    payload[i] ^= mask[i % 4];

                frame.Payload = payload;
                frame.TotalSize += frame.Length + 4;
                return frame;
            }
            else if (reader.CanSeek && frame.Length > reader.Remaining) {
                frame.Incomplete = true;
                return frame;
            }

            frame.Payload = await reader.ReadBytesAsync(frame.Length, cancellationToken);
            frame.TotalSize += frame.Length;

            return frame;
        }
    }
}