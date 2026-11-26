namespace Zorbo.Data.Converters
{
    public class BinaryDateTimeConverter : BinaryConverter<DateTime>
    {
        public override DateTime Read(ZBinaryReader reader) {
            return new DateTime(reader.ReadInt64(), DateTimeKind.Utc).ToLocalTime();
        }

        public override async Task<DateTime> ReadAsync(ZBinaryReader reader, CancellationToken cancellationToken = default) {
            return new DateTime(await reader.ReadInt64Async(cancellationToken), DateTimeKind.Utc).ToLocalTime();
        }

        public override void Write(ZBinaryWriter writer, DateTime value) {
            if (value.Kind != DateTimeKind.Utc)
                value = value.ToUniversalTime();
            writer.Write(value.Ticks);
        }

        public override async Task WriteAsync(ZBinaryWriter writer, DateTime value, CancellationToken cancellationToken = default) {
            if (value.Kind != DateTimeKind.Utc)
                value = value.ToUniversalTime();
            await writer.WriteAsync(value.Ticks, cancellationToken);
        }
    }
}