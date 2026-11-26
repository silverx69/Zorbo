namespace Zorbo.Chat.Messages
{
    [ChatMessage(MessageId.SERVER_LOGIN_ACK)]
    public class ServerLoginAck : ClientProfile
    {
        public ServerLoginAck() { }

        public ServerLoginAck(IClientProfile profile) : base(profile) { }
    }
}