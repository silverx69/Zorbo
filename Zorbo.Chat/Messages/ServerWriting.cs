using Zorbo.Data.Annotations;

namespace Zorbo.Chat.Messages
{
    [ChatMessage(MessageId.SERVER_WRITING)]
    public class ServerWriting
    {
        [GuidNotEmpty]
        public Guid Sender { get; set; }

        public bool IsWriting { get; set; }
    }
}