using System.Text.Json.Serialization;
using Zorbo.Data;

namespace Zorbo.Net.Messages
{
    public class MessageResult
    {
        public ushort Id { get; set; }

        public object Message { get; set; }

        [BinaryIgnore, JsonIgnore]
        public MessageType Type { get; set; }

        public MessageResult(ControlMessage message) 
            : this(0, MessageType.Binary, message) { }

        public MessageResult(ushort id, MessageType msgType, object message) {
            Id = id;
            Type = msgType;
            Message = message;
        }
    }

    public interface IMessageConverter
    {
        Task WriteAsync(ZBinaryWriter writer, object value, MessageType type, CancellationToken cancellationToken = default);
        Task<MessageResult> ReadAsync(ZBinaryReader reader, MessageType type, CancellationToken cancellationToken = default);
    }
}
