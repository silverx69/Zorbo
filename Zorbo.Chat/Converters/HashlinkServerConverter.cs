using Zorbo.Chat.Messages;
using Zorbo.Data;

namespace Zorbo.Chat.Converters
{
    public class HashlinkServerConverter : BinaryConverter<ServerDetails>
    {
        public override ServerDetails Read(ZBinaryReader reader) {
            return new ServerDetails() {
                Profile = new ServerProfile() {
                    Name = reader.ReadString(),
                    Language = (Language)reader.ReadByte()
                },
                HostName = reader.ReadString(),
                HostPort = reader.ReadUInt16()
            };
        }

        public override async Task<ServerDetails> ReadAsync(ZBinaryReader reader, CancellationToken cancellationToken = default) {
            return new ServerDetails() {
                Profile = new ServerProfile() {
                    Name = await reader.ReadStringAsync(cancellationToken),
                    Language = (Language)await reader.ReadByteAsync(cancellationToken)
                },
                HostName = await reader.ReadStringAsync(cancellationToken),
                HostPort = await reader.ReadUInt16Async(cancellationToken)
            };
        }

        public override void Write(ZBinaryWriter writer, ServerDetails value) {
            writer.Write(value.Profile.Name);
            writer.Write((byte)value.Profile.Language);
            writer.Write(value.HostName);
            writer.Write(value.HostPort);
        }

        public override async Task WriteAsync(ZBinaryWriter writer, ServerDetails value, CancellationToken cancellationToken = default) {
            await writer.WriteAsync(value.Profile.Name, cancellationToken);
            await writer.WriteAsync((byte)value.Profile.Language, cancellationToken);
            await writer.WriteAsync(value.HostName, cancellationToken);
            await writer.WriteAsync(value.HostPort, cancellationToken);
        }
    }
}
