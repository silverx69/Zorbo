namespace Zorbo.Chat.Messages
{
    [ChatMessage(MessageId.SERVER_USERLIST)]
    public class ServerUserlist
    {
        public List<ClientProfile> Users { get; set; } = [];
    }
}
