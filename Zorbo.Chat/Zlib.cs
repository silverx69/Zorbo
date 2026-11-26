using ICSharpCode.SharpZipLib.Zip.Compression;
using ICSharpCode.SharpZipLib.Zip.Compression.Streams;

namespace Zorbo.Chat
{
    public static class Zlib
    {
        public static byte[] Compress(byte[] input) {
            using var stream = new MemoryStream();
            Compress(stream, input);
            return stream.ToArray();
        }

        public static void Compress(Stream output, byte[] input) {
            using var stream = new MemoryStream(input, true);
            Compress(output, stream);
        }

        public static void Compress(Stream output, Stream input) {
            using var deflater = new DeflaterOutputStream(output);
            deflater.IsStreamOwner = false;
            input.CopyTo(deflater);
            deflater.Finish();
        }

        public static void Compress(this Stream stream) {
            if (!(stream.CanRead && stream.CanWrite))
                throw new InvalidOperationException("Stream must support reading and writing to do in-place compression.");

            using var tmpStream = new MemoryStream();
            stream.CopyTo(tmpStream);

            stream.SetLength(0);
            tmpStream.Position = 0;

            using var output = new DeflaterOutputStream(stream, new Deflater(9));
            output.IsStreamOwner = false;

            tmpStream.CopyTo(output);
            output.Finish();
        }

        public static async Task<byte[]> CompressAsync(byte[] input) {
            using var stream = new MemoryStream();
            await CompressAsync(stream, input);
            return stream.ToArray();
        }

        public static async Task CompressAsync(Stream output, byte[] input) {
            using var stream = new MemoryStream(input, true);
            await CompressAsync(output, stream);
        }

        public static async Task CompressAsync(Stream output, Stream input) {
            using var deflater = new DeflaterOutputStream(output);
            deflater.IsStreamOwner = false;
            await input.CopyToAsync(deflater);
            await deflater.FinishAsync(default);
        }

        public static async Task CompressAsync(this Stream stream) {
            if (!(stream.CanRead && stream.CanWrite))
                throw new InvalidOperationException("Stream must support reading and writing to do in-place compression.");

            using var tmpStream = new MemoryStream();
            await stream.CopyToAsync(tmpStream);

            stream.SetLength(0);
            tmpStream.Position = 0;

            using var output = new DeflaterOutputStream(stream, new Deflater(9));
            output.IsStreamOwner = false;

            await tmpStream.CopyToAsync(output);
            await output.FinishAsync(default);
        }

        public static byte[] Decompress(byte[] input) {
            using var stream = new MemoryStream();
            Decompress(stream, input);
            return stream.ToArray();
        }

        public static void Decompress(Stream output, byte[] input) {
            using var stream = new MemoryStream(input, true);
            Decompress(output, stream);
        }

        public static void Decompress(Stream output, Stream input) {
            using var inflater = new InflaterInputStream(input);
            inflater.IsStreamOwner = false;
            inflater.CopyTo(output);
            output.Flush();
        }

        public static void Decompress(this Stream stream) {
            if (!(stream.CanRead && stream.CanWrite))
                throw new InvalidOperationException("Stream must support reading and writing to do in-place decompression.");

            using var tmpStream = new MemoryStream();
            stream.CopyTo(tmpStream);

            stream.SetLength(0);
            tmpStream.Position = 0;

            using var output = new InflaterInputStream(tmpStream);
            output.IsStreamOwner = false;

            output.CopyTo(stream);
            stream.Flush();
        }

        public static async Task<byte[]> DecompressAsync(byte[] input) {
            using var stream = new MemoryStream();
            await DecompressAsync(stream, input);
            return stream.ToArray();
        }

        public static async Task DecompressAsync(Stream output, byte[] input) {
            using var stream = new MemoryStream(input, true);
            await DecompressAsync(output, stream);
        }

        public static async Task DecompressAsync(Stream output, Stream input) {
            using var inflater = new InflaterInputStream(input);
            inflater.IsStreamOwner = false;
            await inflater.CopyToAsync(output);
            await output.FlushAsync();
        }

        public static async Task DecompressAsync(this Stream stream) {
            if (!(stream.CanRead && stream.CanWrite))
                throw new InvalidOperationException("Stream must support reading and writing to do in-place decompression.");

            using var tmpStream = new MemoryStream();
            await stream.CopyToAsync(tmpStream);

            stream.SetLength(0);
            tmpStream.Position = 0;

            using var output = new InflaterInputStream(tmpStream);
            output.IsStreamOwner = false;

            await output.CopyToAsync(stream);
            await stream.FlushAsync();
        }
    }
}
