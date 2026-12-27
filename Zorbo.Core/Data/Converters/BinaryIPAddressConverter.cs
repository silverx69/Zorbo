using System.Net;

namespace Zorbo.Data.Converters
{
    public class BinaryIPAddressConverter : BinaryConverter<IPAddress>
    {
        public override IPAddress Read(ZBinaryReader reader) {
            int length = reader.Read7BitEncodedInt();
            if (length == 0) return null;

            return new IPAddress(reader.ReadBytes(length));
        }

        public override async Task<IPAddress> ReadAsync(ZBinaryReader reader, CancellationToken cancellationToken = default) {
            int length = await reader.Read7BitEncodedIntAsync(cancellationToken);
            if (length == 0) return null;

            return new IPAddress(await reader.ReadBytesAsync(length, cancellationToken));
        }

        public override void Write(ZBinaryWriter writer, IPAddress value) {
            if (value is null)
                writer.Write7BitEncodedInt(0);
            else {
                byte[] b = value.GetAddressBytes();
                writer.Write7BitEncodedInt(b.Length);
                writer.Write(b);
            }
        }

        public override async Task WriteAsync(ZBinaryWriter writer, IPAddress value, CancellationToken cancellationToken = default) {
            if (value is null)
                await writer.Write7BitEncodedIntAsync(0, cancellationToken);
            else {
                byte[] b = value.GetAddressBytes();
                await writer.Write7BitEncodedIntAsync(b.Length, cancellationToken);
                await writer.WriteAsync(b, cancellationToken);
            }
        }
    }
}
