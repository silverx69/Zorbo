using System.ComponentModel.DataAnnotations;
using Zorbo.Data.Annotations;

namespace Zorbo.Chat.Messages
{
    [ChatMessage(MessageId.CLIENT_PRIVATE)]
    public class ClientPrivate
    {
        [GuidNotEmpty]
        public Guid Target { get; set; }

        [StringLength(1024)]
        public string Message { get; set; }

        public ClientPrivate() { }

        public ClientPrivate(Guid target, string message) {
            Target = target;
            Message = message;
        }
    }
}