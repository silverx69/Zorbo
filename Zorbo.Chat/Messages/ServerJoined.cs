namespace Zorbo.Chat.Messages
{
    [ChatMessage(MessageId.SERVER_JOINED)]
    public class ServerJoined : ClientProfile
    {
        public ServerJoined() { }

        public ServerJoined(IClientProfile profile) : base(profile) { }
    }
}