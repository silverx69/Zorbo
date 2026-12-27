using System.Security;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Zorbo.Data.Converters
{
    public class JsonSecureStringConverter : JsonConverter<SecureString>
    {
        public override SecureString Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) {
            var secureString = reader.GetString().ToSecureString();
            secureString?.MakeReadOnly();
            return secureString;
        }

        public override void Write(Utf8JsonWriter writer, SecureString value, JsonSerializerOptions options) {
            writer.WriteStringValue(value.ToNativeString());
        }
    }
}
