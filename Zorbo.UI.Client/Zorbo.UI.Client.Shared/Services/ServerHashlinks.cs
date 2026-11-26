using Zorbo.Chat;
using Zorbo.Chat.Converters;
using Zorbo.Chat.Messages;

namespace Zorbo.UI.Client.Shared.Services
{
    public static class ServerHashlinks
    {
        static readonly HashlinkServerConverter converter = new();

        public static ServerDetails FromHashlink(string hashlink) {
            return Hashlinks.DecodeHash<ServerDetails>(hashlink, converter).Data;
        }

        public static string ToHashlink(this ServerDetails details) {
            return Hashlinks.EncodeHash(new Hashlink<ServerDetails>(HashlinkType.Chatroom, details), converter);
        }
    }
}
