using Zorbo.Data.Annotations;

namespace Zorbo.Chat.Messages
{
    [ChatMessage(MessageId.SERVER_PARTED)]
    public class ServerParted
    {
        [GuidNotEmpty]
        public Guid Guid { get; set; }

        public ServerParted() { }
        public ServerParted(Guid guid) { Guid = guid; }
    }
}