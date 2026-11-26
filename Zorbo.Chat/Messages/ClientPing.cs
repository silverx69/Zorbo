namespace Zorbo.Chat.Messages
{
    [ChatMessage(MessageId.CLIENT_PING)]
    public class ClientPing
    {
        public DateTime Timestamp { get; set; } = DateTime.Now;
    }
}