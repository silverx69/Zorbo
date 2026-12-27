using System.Security;

namespace Zorbo.Data.Converters
{
    public class BinarySecureStringConverter : BinaryConverter<SecureString>
    {
        public override SecureString Read(ZBinaryReader reader) {
            var secureString = reader.ReadString().ToSecureString();
            secureString?.MakeReadOnly();
            return secureString;
        }

        public override async Task<SecureString> ReadAsync(ZBinaryReader reader, CancellationToken cancellationToken = default) {
            var secureString = (await reader.ReadStringAsync(cancellationToken)).ToSecureString();
            secureString?.MakeReadOnly();
            return secureString;
        }

        public override void Write(ZBinaryWriter writer, SecureString value) {
            writer.Write(value.ToNativeString());
        }

        public override async Task WriteAsync(ZBinaryWriter writer, SecureString value, CancellationToken cancellationToken = default) {
            await writer.WriteAsync(value.ToNativeString(), cancellationToken);
        }
    }
}