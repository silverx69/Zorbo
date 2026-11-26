using System.ComponentModel.DataAnnotations;
using Zorbo.Data.Annotations;

namespace Zorbo.Chat.Messages
{
    [ChatMessage(MessageId.SERVER_PRIVATE)]
    public class ServerPrivate
    {
        public ulong Id { get; set; }

        [GuidNotEmpty]
        public Guid Sender { get; set; }

        [StringLength(1024)]
        public string Message { get; set; }
    }
}
