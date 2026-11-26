using Zorbo.Net;

namespace Zorbo.Chat.Messages
{
    public class ClientReceivedEventArgs : ReceivedEventArgs
    {
        public MessageId MessageId {
            get { return (MessageId)base.Id; }
        }

        public ClientReceivedEventArgs(ReceivedEventArgs e)
            : base(e.Id, e.Message, e.MessageType) { }
    }
}