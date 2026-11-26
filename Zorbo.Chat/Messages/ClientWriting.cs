namespace Zorbo.Chat.Messages
{
    [ChatMessage(MessageId.CLIENT_WRITING)]
    public class ClientWriting
    {
        public bool IsWriting { get; set; }

        public ClientWriting() { }

        public ClientWriting(bool isWriting) { IsWriting = isWriting; }
    }
}
