using System.IO.Compression;

namespace Zorbo.Compression
{
    public static class Deflate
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
            using var deflater = new DeflateStream(output, CompressionLevel.SmallestSize, true);
            input.CopyTo(deflater);
            deflater.Flush();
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
            using var deflater = new DeflateStream(output, CompressionLevel.SmallestSize, true);
            await input.CopyToAsync(deflater);
            await deflater.FlushAsync();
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
            using var inflater = new DeflateStream(input, CompressionMode.Decompress, true);
            inflater.CopyTo(output);
            output.Flush();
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
            using var inflater = new DeflateStream(input, CompressionMode.Decompress, true);
            await inflater.CopyToAsync(output);
            await output.FlushAsync();
        }
    }
}
