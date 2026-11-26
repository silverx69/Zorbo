using Zorbo.Data.Annotations;

namespace Zorbo.Chat.Messages
{
    public enum PrivateError : byte
    {
        Offline,
        Ignored
    }

    [ChatMessage(MessageId.SERVER_PRIVATE_ERROR)]
    public class ServerPrivateError
    {
        [GuidNotEmpty]
        public Guid Target { get; set; }

        public PrivateError Code { get; set; }
    }
}
