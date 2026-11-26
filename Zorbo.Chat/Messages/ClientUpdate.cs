namespace Zorbo.Chat.Messages
{
    [ChatMessage(MessageId.CLIENT_UPDATE)]
    public class ClientUpdate : ClientProfile
    {
        public ClientUpdate() { }

        public ClientUpdate(IClientProfile profile) : base(profile) { }
    }
}